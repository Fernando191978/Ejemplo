using Ejemplo.API.DTOs.Security;
using Ejemplo.DAL.interfaces;
using Ejemplo.Domain.Exceptions;
using Ejemplo.Domain.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ejemplo.API.Controllers.Security;

[ApiController]
[Route("api/ban")]
[Authorize(Policy = "Admin")]
public class BanController(IUnitOfWork datebase) : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> Create(
        [FromBody] CreateBanRequest request)
    {
        if (request.UserId <= 0)
            throw new ValidationException("El ID es obligatorio.");

        if (string.IsNullOrWhiteSpace(request.Reason) ||
            request.Reason.Length > 500)
            throw new ValidationException(
                "El motivo es obligatorio y admite hasta 500 caracteres.");

        DateTime banDate = DateTime.SpecifyKind(
            request.BanDate.Date, DateTimeKind.Utc);

        DateTime unbanDate = DateTime.SpecifyKind(
            request.UnbanDate.Date, DateTimeKind.Utc);

        if (unbanDate <= banDate || unbanDate <= DateTime.UtcNow)
            throw new ValidationException(
                "La fecha de desban debe ser posterior al inicio y al momento actual.");

        var user = await datebase.UserRepository
            .GetByIdAsync(request.UserId);

        if (user == null || user.IsDeleted)
            throw new BusinessNotFoundException(
                "Usuario no encontrado.");

        var bans = await datebase.BanRepository
            .GetByUserIdAsync(request.UserId);

        if (bans.Any(b =>
            b.RevokedAt == null &&
            b.BanDate < unbanDate &&
            b.UnbanDate > banDate))
        {
            throw new BusinessConflictException(
                "El usuario ya tiene un baneo para ese período.");
        }

        Ban ban = new Ban
        {
            UserId = request.UserId,
            Reason = request.Reason.Trim(),
            BanDate = banDate,
            UnbanDate = unbanDate
        };

        await datebase.BanRepository.AddAsync(ban);

        user.ClearRefreshToken();
        await datebase.UserRepository.Update(user);

        await datebase.SaveChangesAsync();

        return StatusCode(201, new ResponseDTO<BanResponse>
        {
            Success = true,
            Message = "Baneo registrado.",
            Code = 201,
            Payload = MapToResponse(ban)
        });
    }

    [HttpGet("user/{userId:long}")]
    public async Task<IActionResult> GetStatus(long userId)
    {
        var user = await datebase.UserRepository.GetByIdAsync(userId);

        if (user == null || user.IsDeleted)
            throw new BusinessNotFoundException(
                "Usuario no encontrado.");

        Ban? ban = await datebase.BanRepository
            .GetActiveByUserIdAsync(userId);

        return Ok(new ResponseDTO<BanResponse?>
        {
            Success = true,
            Message = "Estado consultado.",
            Code = 200,
            Payload = ban == null ? null : MapToResponse(ban)
        });
    }

    [HttpDelete("{userId:long}")]
    public async Task<IActionResult> Unban(long userId)
    {
        var bans = await datebase.BanRepository
            .GetByUserIdAsync(userId);

        var pending = bans.Where(b =>
            b.RevokedAt == null &&
            b.UnbanDate > DateTime.UtcNow).ToList();

        if (pending.Count == 0)
            throw new BusinessNotFoundException(
                "El usuario no tiene baneos vigentes o pendientes.");

        foreach (Ban ban in pending)
        {
            ban.RevokedAt = DateTime.UtcNow;
            await datebase.BanRepository.Update(ban);
        }

        await datebase.SaveChangesAsync();

        return Ok(new ResponseDTO<object>
        {
            Success = true,
            Message = "Usuario desbaneado.",
            Code = 200,
            Payload = null
        });
    }

    private static BanResponse MapToResponse(Ban ban)
    {
        return new BanResponse
        {
            Id = ban.Id,
            UserId = ban.UserId,
            Reason = ban.Reason,
            BanDate = ban.BanDate,
            UnbanDate = ban.UnbanDate,
            RevokedAt = ban.RevokedAt,
            IsActive = ban.IsActive()
        };
    }
}