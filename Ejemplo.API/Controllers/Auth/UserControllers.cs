using Ejemplo.DAL.interfaces;
using Ejemplo.Domain.Exceptions;
using Ejemplo.Domain.Auth;
using Ejemplo.Domain.FileSystem;
using Ejemplo.API.DTOs.Auth;
using Ejemplo.API.Utils;
using Ejemplo.API.Controllers.Auth.UserDtos;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using System.Security.Claims;
using System.Text.RegularExpressions;

namespace Ejemplo.API.Controllers.Auth;

[ApiController]
[Route("api/user")]
public class UserControllers : ControllerBase
{
    private readonly IUnitOfWork datebase;
    private readonly IWebHostEnvironment env;
    private readonly IConfiguration config;
    private readonly JwtTokenGenerator generator;
    private readonly EmailSender email;

    public UserControllers(
        IUnitOfWork datebase,
        IWebHostEnvironment env,
        IConfiguration config,
        JwtTokenGenerator generator,
        EmailSender email)
    {
        this.datebase = datebase;
        this.env = env;
        this.config = config;
        this.generator = generator;
        this.email = email;
    }

    [HttpPost("create")]
    public async Task<IActionResult> Create(
        [FromForm] CreateUserRequest request)
    {
        await ValidateUser(request);

        Image? image = await TriggerImage(request);
        User user = CreateUser(request, image);

        await datebase.UserRepository.Create(user);
        await datebase.SaveChangesAsync();

        return Ok(new ResponseDTO<CreateUserResponse>
        {
            Success = true,
            Message = "Usuario creado exitosamente.",
            Code = 200,
            Payload = new CreateUserResponse
            {
                Username = user.UserName,
                avatarUrl = user.GetAvatarUrl()
            }
        });
    }

    private static User CreateUser(
        CreateUserRequest request, Image? image)
    {
        User user = new User
        {
            Name = request.Name,
            LastName = request.LastName,
            Email = request.Email,
            UserName = request.Username,
            Image = image
        };

        user.SetPassword(request.Password);

        return user;
    }

    [HttpPut("me/update-avatar")]
    [Authorize]
    public async Task<IActionResult> UpdateAvatar(
        [FromForm] UpdateAvatarRequest request)
    {
        if (request.file == null)
            throw new ValidationException(
                "El archivo de imagen es obligatorio.");

        User user = await GetAuthenticatedUser();
        Image? oldImage = user.Image;

        user.Image = await TriggerImage(
            new CreateUserRequest { file = request.file });

        await datebase.UserRepository.Update(user);
        await datebase.SaveChangesAsync();

        await DeleteOldImageIfExists(oldImage);

        return Ok(new ResponseDTO<object>
        {
            Success = true,
            Message = "Avatar actualizado.",
            Code = 200,
            Payload = null
        });
    }

    private async Task<User> GetAuthenticatedUser()
    {
        if (!long.TryParse(
                User.FindFirstValue(ClaimTypes.NameIdentifier),
                out long userId))
        {
            throw new InvalidCredentialsException("Token inválido.");
        }

        User? user = await datebase.UserRepository.GetByIdAsync(userId);

        if (user == null || user.IsDeleted)
            throw new BusinessNotFoundException(
                "Usuario no encontrado.");

        return user;
    }

    private async Task DeleteOldImageIfExists(Image? oldImage)
    {
        if (oldImage == null)
            return;

        await datebase.ImageRepository.Delete(oldImage);
        await datebase.SaveChangesAsync();

        FileStorageService storage = new FileStorageService(env);
        await storage.DeleteFileAsync(oldImage.StoragePath);
    }

    private async Task<Image?> TriggerImage(CreateUserRequest request)
    {
        if (request.file == null)
            return null;

        await using var stream = request.file.OpenReadStream();
        using var ms = new MemoryStream();

        await stream.CopyToAsync(ms);

        FileStorageService storage = new FileStorageService(env);

        return await storage.SaveImageAsync(
            ms.ToArray(), request.file.FileName);
    }

    private async Task ValidateUser(CreateUserRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
            throw new ValidationException(
                "El nombre no puede estar vacío.");

        if (string.IsNullOrWhiteSpace(request.LastName))
            throw new ValidationException(
                "El apellido no puede estar vacío.");

        if (string.IsNullOrWhiteSpace(request.Email))
            throw new ValidationException(
                "El email no puede estar vacío.");

        if (string.IsNullOrWhiteSpace(request.Username))
            throw new ValidationException(
                "El nombre de usuario no puede estar vacío.");

        if (string.IsNullOrWhiteSpace(request.Password))
            throw new ValidationException(
                "La contraseña no puede estar vacía.");

        ValidatePassword(request.Password);

        User? existing = await datebase.UserRepository
            .GetByUserNameAsync(request.Username);

        if (existing != null)
            throw new ValidationException(
                "El nombre de usuario ya está en uso.");
    }

    private static void ValidatePassword(string password)
    {
        var regex = new Regex(
            @"^(?=.*[a-z])(?=.*[A-Z])(?=.*\d).{8,}$");

        if (string.IsNullOrEmpty(password) || !regex.IsMatch(password))
            throw new ValidationException(
                "La contraseña debe tener mínimo 8 caracteres, " +
                "1 mayúscula, 1 minúscula y 1 número.");
    }

    [HttpPost("login")]
    public async Task<IActionResult> Login(
        [FromBody] LoginRequest request)
    {
        User user = await ValidateCredentials(request);

        string token = generator.GenerateToken(user.Id);
        string refreshToken = user.GenerateRefreshToken();

        await datebase.UserRepository.Update(user);
        await datebase.SaveChangesAsync();

        return Ok(new ResponseDTO<LoginResponse>
        {
            Success = true,
            Message = "Login exitoso.",
            Code = 200,
            Payload = new LoginResponse
            {
                Id = user.Id,
                Username = user.UserName,
                UrlAvatar = user.GetAvatarUrl(),
                Token = token,
                RefreshToken = refreshToken
            }
        });
    }

    private async Task<User> ValidateCredentials(LoginRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Username) ||
            string.IsNullOrWhiteSpace(request.Password))
        {
            throw new InvalidCredentialsException(
                "El usuario y la contraseña son obligatorios.");
        }

        User? user = await datebase.UserRepository
            .GetByUserNameAsync(request.Username);

        if (user == null ||
            user.IsDeleted ||
            !user.IsPassword(request.Password))
        {
            throw new InvalidCredentialsException(
                "Nombre de usuario o contraseña incorrectos.");
        }

        await ValidateBan(user.Id);

        return user;
    }

    private async Task ValidateBan(long userId)
    {
        var ban = await datebase.BanRepository
            .GetActiveByUserIdAsync(userId);

        if (ban != null)
        {
            throw new InvalidCredentialsException(
                $"Tu cuenta está baneada hasta el {ban.UnbanDate:dd/MM/yyyy}. " +
                $"Motivo: {ban.Reason}");
        }
    }

    [HttpPost("refresh-token")]
    public async Task<IActionResult> RefreshToken(
        [FromBody] RefreshTokenRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.RefreshToken))
            throw new InvalidCredentialsException(
                "Refresh token requerido.");

        User? user = await datebase.UserRepository
            .GetByRefreshTokenAsync(request.RefreshToken);

        if (user == null ||
            user.IsDeleted ||
            !user.HasValidRefreshToken())
        {
            throw new InvalidCredentialsException(
                "Refresh token inválido o expirado.");
        }

        await ValidateBan(user.Id);

        string token = generator.GenerateToken(user.Id);
        string refreshToken = user.GenerateRefreshToken();

        await datebase.UserRepository.Update(user);
        await datebase.SaveChangesAsync();

        return Ok(new ResponseDTO<RefreshTokenResponse>
        {
            Success = true,
            Message = "Token renovado.",
            Code = 200,
            Payload = new RefreshTokenResponse
            {
                Token = token,
                RefreshToken = refreshToken
            }
        });
    }

    [HttpPost("logout")]
    [Authorize]
    public async Task<IActionResult> Logout()
    {
        User user = await GetAuthenticatedUser();

        user.ClearRefreshToken();

        await datebase.UserRepository.Update(user);
        await datebase.SaveChangesAsync();

        return Ok(new ResponseDTO<object>
        {
            Success = true,
            Message = "Sesión cerrada.",
            Code = 200,
            Payload = null
        });
    }

    [HttpPost("forgot-password")]
    public async Task<IActionResult> ForgotPassword(
        [FromBody] ForgotPasswordRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Email))
            throw new ValidationException("El email es obligatorio.");

        User? user = await datebase.UserRepository
            .GetByEmailAsync(request.Email);

        if (user != null && !user.IsDeleted)
        {
            string token = user.GenerateResetPasswordToken();

            await datebase.UserRepository.Update(user);
            await datebase.SaveChangesAsync();

            string link =
                $"{config["FrontendUrl"]}/reset-password?token={token}";

            await email.SendAsync(
                user.Email,
                "Recuperar contraseña",
                $"Hacé clic en el siguiente enlace para restablecer tu contraseña: {link}");
        }

        return Ok(new ResponseDTO<object>
        {
            Success = true,
            Message = "Si el email existe, recibirás instrucciones.",
            Code = 200,
            Payload = null
        });
    }

    [HttpPut("change-password")]
    [Authorize]
    public async Task<IActionResult> ChangePassword(
        [FromBody] ChangePasswordRequest request)
    {
        User user = await GetAuthenticatedUser();

        if (!user.IsPassword(request.CurrentPassword))
            throw new ValidationException(
                "La contraseña actual es incorrecta.");

        ValidatePassword(request.NewPassword);

        user.SetPassword(request.NewPassword);
        user.ClearRefreshToken();

        await datebase.UserRepository.Update(user);
        await datebase.SaveChangesAsync();

        return Ok(new ResponseDTO<object>
        {
            Success = true,
            Message = "Contraseña actualizada.",
            Code = 200,
            Payload = null
        });
    }

    [HttpPost("reset-password")]
    public async Task<IActionResult> ResetPassword(
        [FromBody] ResetPasswordRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Token))
            throw new ValidationException("El token es obligatorio.");

        User? user = await datebase.UserRepository
            .GetByResetTokenAsync(request.Token);

        if (user == null ||
            user.IsDeleted ||
            !user.HasValidResetToken())
        {
            throw new ValidationException(
                "Token inválido o expirado.");
        }

        ValidatePassword(request.NewPassword);

        user.SetPassword(request.NewPassword);
        user.ClearResetPasswordToken();
        user.ClearRefreshToken();

        await datebase.UserRepository.Update(user);
        await datebase.SaveChangesAsync();

        return Ok(new ResponseDTO<object>
        {
            Success = true,
            Message = "Contraseña restablecida.",
            Code = 200,
            Payload = null
        });
    }

    [HttpGet("check-username/{username}")]
    public async Task<IActionResult> CheckUsername(string username)
    {
        if (string.IsNullOrWhiteSpace(username))
            throw new ValidationException(
                "El nombre de usuario es obligatorio.");

        User? existing = await datebase.UserRepository
            .GetByUserNameAsync(username);

        return Ok(new ResponseDTO<CheckUsernameResponse>
        {
            Success = true,
            Message = "OK",
            Code = 200,
            Payload = new CheckUsernameResponse
            {
                Available = existing == null
            }
        });
    }

    [HttpGet("get-me")]
    [Authorize]
    public async Task<IActionResult> GetMe()
    {
        User user = await GetAuthenticatedUser();

        return Ok(new ResponseDTO<UserResponse>
        {
            Success = true,
            Message = "OK",
            Code = 200,
            Payload = MapToResponse(user)
        });
    }

    [HttpPut("update-me")]
    [Authorize]
    public async Task<IActionResult> UpdateMe(
        [FromBody] UpdateUserRequest request)
    {
        User user = await GetAuthenticatedUser();

        if (!string.IsNullOrWhiteSpace(request.Username) &&
            request.Username != user.UserName)
        {
            User? existing = await datebase.UserRepository
                .GetByUserNameAsync(request.Username);

            if (existing != null)
                throw new BusinessConflictException(
                    "El nombre de usuario ya está en uso.");

            user.UserName = request.Username;
        }

        if (!string.IsNullOrWhiteSpace(request.Email))
            user.Email = request.Email;

        await datebase.UserRepository.Update(user);
        await datebase.SaveChangesAsync();

        return Ok(new ResponseDTO<UserResponse>
        {
            Success = true,
            Message = "Perfil actualizado.",
            Code = 200,
            Payload = MapToResponse(user)
        });
    }

    [HttpDelete("delete-me")]
    [Authorize]
    public async Task<IActionResult> DeleteMe()
    {
        User user = await GetAuthenticatedUser();

        user.IsDeleted = true;
        user.ClearRefreshToken();

        await datebase.UserRepository.Update(user);
        await datebase.SaveChangesAsync();

        return Ok(new ResponseDTO<object>
        {
            Success = true,
            Message = "Cuenta eliminada.",
            Code = 200,
            Payload = null
        });
    }

    [HttpGet]
    [Authorize(Policy = "Admin")]
    public async Task<IActionResult> GetAll(
        [FromQuery] int page = 1,
        [FromQuery] int size = 5)
    {
        if (page < 1 || size < 1 || size > 100)
            throw new ValidationException(
                "La página y el tamaño deben ser válidos.");

        IEnumerable<User> users = await datebase.UserRepository
            .GetAllAsync(page, size);

        int totalCount = await datebase.UserRepository.CountAsync();
        int totalPages = (int)Math.Ceiling((double)totalCount / size);

        return Ok(new ResponseDTO<object>
        {
            Success = true,
            Message = "OK",
            Code = 200,
            Payload = new
            {
                users = users.Select(MapToResponse),
                totalPages
            }
        });
    }

    [HttpGet("search")]
    [Authorize(Policy = "Admin")]
    public async Task<IActionResult> Search([FromQuery] string query)
    {
        if (string.IsNullOrWhiteSpace(query))
            throw new ValidationException(
                "Ingresá un ID, nombre o username.");

        IEnumerable<User> users = await datebase.UserRepository
            .SearchAsync(query.Trim(), 20);

        return Ok(new ResponseDTO<IEnumerable<UserResponse>>
        {
            Success = true,
            Message = "Usuarios encontrados.",
            Code = 200,
            Payload = users.Select(MapToResponse)
        });
    }

    [HttpGet("{id:long}")]
    [Authorize]
    public async Task<IActionResult> GetById(long id)
    {
        User? user = await datebase.UserRepository.GetByIdAsync(id);

        if (user == null || user.IsDeleted)
            throw new BusinessNotFoundException(
                "Usuario no encontrado.");

        return Ok(new ResponseDTO<UserResponse>
        {
            Success = true,
            Message = "OK",
            Code = 200,
            Payload = MapToResponse(user)
        });
    }

    [HttpDelete("{id:long}")]
    [Authorize(Policy = "Admin")]
    public async Task<IActionResult> Delete(long id)
    {
        User? user = await datebase.UserRepository.GetByIdAsync(id);

        if (user == null || user.IsDeleted)
            throw new BusinessNotFoundException(
                "Usuario no encontrado.");

        user.IsDeleted = true;
        user.ClearRefreshToken();

        await datebase.UserRepository.Update(user);
        await datebase.SaveChangesAsync();

        return Ok(new ResponseDTO<object>
        {
            Success = true,
            Message = "Usuario eliminado.",
            Code = 200,
            Payload = null
        });
    }

    private static UserResponse MapToResponse(User user)
    {
        return new UserResponse
        {
            Id = user.Id,
            Username = user.UserName,
            Email = user.Email,
            AvatarUrl = user.GetAvatarUrl(),
            CreatedAt = user.CreatedAt,
            IsFollowing = false
        };
    }
}