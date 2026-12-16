using System.Net;
using System.Security.Claims;
using Ejemplo.API.DTOs.Comment;
using Ejemplo.API.Utils;
using Ejemplo.DAL.interfaces;
using Ejemplo.Domain.Auth;
using Ejemplo.Domain.Exceptions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using CommentEntity = Ejemplo.Domain.Post.Comment;

namespace Ejemplo.API.Controllers.Comment;

[ApiController]
[Route("api/comment")]
[Authorize]
public class CommentController : ControllerBase
{
    private readonly IUnitOfWork database;

    public CommentController(IUnitOfWork database)
    {
        this.database = database;
    }

    // GET /api/comment/post/12?page=1&size=10
    [HttpGet("post/{postId:long}")]
    public async Task<IActionResult> GetByPost(
        long postId,
        [FromQuery] int page = 1,
        [FromQuery] int size = 10)
    {
        if (page < 1 || size < 1)
            throw new ValidationException(
                "La página y el tamaño deben ser mayores que cero.");

        var post = await database.PostRepository.GetByIdAsync(postId);

        if (post == null)
            throw new BusinessNotFoundException(
                "Publicación no encontrada.");

        IEnumerable<CommentEntity> comments =
            await database.CommentRepository.GetByPostIdAsync(
                postId, page, size);

        return Ok(new ResponseDTO<IEnumerable<CommentResponse>>
        {
            Success = true,
            Message = "OK",
            Code = (int)HttpStatusCode.OK,
            Payload = comments.Select(mapToResponse)
        });
    }

    // POST /api/comment/post/12
    [HttpPost("post/{postId:long}")]
    public async Task<IActionResult> Create(
        long postId,
        [FromBody] CreateCommentRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Content))
            throw new ValidationException(
                "El comentario no puede estar vacío.");

        User user = await getAuthenticatedUser();

        var post = await database.PostRepository.GetByIdAsync(postId);

        if (post == null)
            throw new BusinessNotFoundException(
                "Publicación no encontrada.");

        CommentEntity comment = new CommentEntity
        {
            Content = request.Content.Trim(),
            CreatedAt = DateTime.UtcNow,
            User = user,
            Post = post
        };

        bool created = await database.CommentRepository.Create(comment);

        if (!created)
            throw new BusinessConflictException(
                "No se pudo crear el comentario.");

        await database.SaveChangesAsync();

        return StatusCode(StatusCodes.Status201Created,
            new ResponseDTO<CommentResponse>
            {
                Success = true,
                Message = "Comentario creado.",
                Code = StatusCodes.Status201Created,
                Payload = mapToResponse(comment)
            });
    }

    // PUT /api/comment/5
    [HttpPut("{id:long}")]
    public async Task<IActionResult> Update(
        long id,
        [FromBody] UpdateCommentRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Content))
            throw new ValidationException(
                "El comentario no puede estar vacío.");

        CommentEntity? comment =
            await database.CommentRepository.GetByIdAsync(id);

        if (comment == null)
            throw new BusinessNotFoundException(
                "Comentario no encontrado.");

        long userId = getAuthenticatedUserId();

        if (comment.User?.Id != userId)
            return Forbid();

        comment.Content = request.Content.Trim();

        await database.CommentRepository.Update(comment);
        await database.SaveChangesAsync();

        return Ok(new ResponseDTO<CommentResponse>
        {
            Success = true,
            Message = "Comentario actualizado.",
            Code = (int)HttpStatusCode.OK,
            Payload = mapToResponse(comment)
        });
    }

    // DELETE /api/comment/5
    [HttpDelete("{id:long}")]
    public async Task<IActionResult> Delete(long id)
    {
        CommentEntity? comment =
            await database.CommentRepository.GetByIdAsync(id);

        if (comment == null)
            throw new BusinessNotFoundException(
                "Comentario no encontrado.");

        long userId = getAuthenticatedUserId();

        bool isCommentOwner = comment.User?.Id == userId;
        bool isPostOwner = comment.Post?.User?.Id == userId;

        if (!isCommentOwner && !isPostOwner)
            return Forbid();

        await database.CommentRepository.Delete(comment);
        await database.SaveChangesAsync();

        return Ok(new ResponseDTO<object>
        {
            Success = true,
            Message = "Comentario eliminado.",
            Code = (int)HttpStatusCode.OK,
            Payload = null
        });
    }

    private async Task<User> getAuthenticatedUser()
    {
        long userId = getAuthenticatedUserId();

        User? user = await database.UserRepository.GetByIdAsync(userId);

        if (user == null || user.IsDeleted)
            throw new BusinessNotFoundException(
                "Usuario no encontrado.");

        return user;
    }

    private long getAuthenticatedUserId()
    {
        string? userIdClaim =
            User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (!long.TryParse(userIdClaim, out long userId))
            throw new UnauthorizedAccessException(
                "No se pudo identificar al usuario autenticado.");

        return userId;
    }

    private static CommentResponse mapToResponse(
        CommentEntity comment)
    {
        return new CommentResponse
        {
            Id = comment.Id,
            UserId = comment.User?.Id ?? 0,
            PostId = comment.Post?.Id ?? 0,
            Content = comment.Content,
            CreatedAt = comment.CreatedAt,
            Username = comment.User?.UserName ?? string.Empty,
            AvatarUrl = comment.User?.GetAvatarUrl()
        };
    }
}