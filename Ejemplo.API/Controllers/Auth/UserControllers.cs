using System.Net;
using System.Security.Claims;
using System.Text.RegularExpressions;
using Ejemplo.API.Controllers.Auth.UserDtos;
using Ejemplo.API.DTOs.Auth;
using Ejemplo.API.Utils;
using Ejemplo.DAL.interfaces;
using Ejemplo.Domain.Auth;
using Ejemplo.Domain.Exceptions;
using Ejemplo.Domain.FileSystem;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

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

    // POST /api/user/create
    [HttpPost("create")]
    public async Task<IActionResult> Create([FromForm] CreateUserRequest request)
    {
        await validateUser(request);

        Image? image = await triggerImage(request);
        User user = createUser(request, image);

        await datebase.UserRepository.Create(user);
        await datebase.SaveChangesAsync();

        CreateUserResponse response = new CreateUserResponse
        {
            Username = user.UserName,
            avatarUrl = user.GetAvatarUrl()
        };

        return Ok(new ResponseDTO<CreateUserResponse>
        {
            Success = true,
            Message = "Usuario creado exitosamente.",
            Code = (int)HttpStatusCode.OK,
            Payload = response
        });
    }

    // PUT /api/user/me/update-avatar
    [HttpPut("me/update-avatar")]
    [Authorize]
    public async Task<IActionResult> UpdateAvatar(
        [FromForm] UpdateAvatarRequest request)
    {
        if (request.file == null)
            throw new ValidationException("El archivo de imagen es obligatorio.");

        User user = await getAuthenticatedUser();
        Image? oldImage = user.Image;

        user.Image = await triggerImage(
            new CreateUserRequest { file = request.file });

        await datebase.UserRepository.Update(user);
        await datebase.SaveChangesAsync();

        await deleteOldImageIfExists(oldImage);

        return Ok(new ResponseDTO<object>
        {
            Success = true,
            Message = "Avatar actualizado.",
            Code = (int)HttpStatusCode.OK,
            Payload = null
        });
    }

    // POST /api/user/login
    [HttpPost("login")]
    public async Task<IActionResult> Login([FromBody] LoginRequest request)
    {
        User user = await validateCredentials(request);

        string token = generator.GenerateToken(user.Id);
        string refreshToken = user.GenerateRefreshToken();

        await datebase.UserRepository.Update(user);
        await datebase.SaveChangesAsync();

        LoginResponse response = new LoginResponse
        {
            Id = user.Id,
            Username = user.UserName,
            UrlAvatar = user.GetAvatarUrl(),
            Token = token,
            RefreshToken = refreshToken
        };

        return Ok(new ResponseDTO<LoginResponse>
        {
            Success = true,
            Message = "Login exitoso.",
            Code = (int)HttpStatusCode.OK,
            Payload = response
        });
    }

    // POST /api/user/refresh-token
    [HttpPost("refresh-token")]
    public async Task<IActionResult> RefreshToken(
        [FromBody] RefreshTokenRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.RefreshToken))
            throw new InvalidCredentialsException("Refresh token requerido.");

        User? user = await datebase.UserRepository
            .GetByRefreshTokenAsync(request.RefreshToken);

        if (user == null || !user.HasValidRefreshToken())
            throw new InvalidCredentialsException(
                "Refresh token inválido o expirado.");

        string newAccessToken = generator.GenerateToken(user.Id);
        string newRefreshToken = user.GenerateRefreshToken();

        await datebase.UserRepository.Update(user);
        await datebase.SaveChangesAsync();

        return Ok(new ResponseDTO<RefreshTokenResponse>
        {
            Success = true,
            Message = "Token renovado.",
            Code = (int)HttpStatusCode.OK,
            Payload = new RefreshTokenResponse
            {
                Token = newAccessToken,
                RefreshToken = newRefreshToken
            }
        });
    }

    // POST /api/user/logout
    [HttpPost("logout")]
    [Authorize]
    public async Task<IActionResult> Logout()
    {
        User user = await getAuthenticatedUser();

        user.ClearRefreshToken();

        await datebase.UserRepository.Update(user);
        await datebase.SaveChangesAsync();

        return Ok(new ResponseDTO<object>
        {
            Success = true,
            Message = "Sesión cerrada.",
            Code = (int)HttpStatusCode.OK,
            Payload = null
        });
    }

    // POST /api/user/forgot-password
    [HttpPost("forgot-password")]
    public async Task<IActionResult> ForgotPassword(
        [FromBody] ForgotPasswordRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Email))
            throw new ValidationException("El email es obligatorio.");

        User? user = await datebase.UserRepository
            .GetByEmailAsync(request.Email.Trim());

        if (user != null)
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
            Code = (int)HttpStatusCode.OK,
            Payload = null
        });
    }

    // PUT /api/user/change-password
    [HttpPut("change-password")]
    [Authorize]
    public async Task<IActionResult> ChangePassword(
        [FromBody] ChangePasswordRequest request)
    {
        User user = await getAuthenticatedUser();

        if (!user.IsPassword(request.CurrentPassword))
            throw new ValidationException("La contraseña actual es incorrecta.");

        ValidatePassword(request.NewPassword);
        user.SetPassword(request.NewPassword);
        user.ClearRefreshToken();

        await datebase.UserRepository.Update(user);
        await datebase.SaveChangesAsync();

        return Ok(new ResponseDTO<object>
        {
            Success = true,
            Message = "Contraseña actualizada.",
            Code = (int)HttpStatusCode.OK,
            Payload = null
        });
    }

    // POST /api/user/reset-password
    [HttpPost("reset-password")]
    public async Task<IActionResult> ResetPassword(
        [FromBody] ResetPasswordRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Token))
            throw new ValidationException("El token es obligatorio.");

        User? user = await datebase.UserRepository
            .GetByResetTokenAsync(request.Token);

        if (user == null || !user.HasValidResetToken())
            throw new ValidationException("Token inválido o expirado.");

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
            Code = (int)HttpStatusCode.OK,
            Payload = null
        });
    }

    // GET /api/user/check-username/{username}
    [HttpGet("check-username/{username}")]
    public async Task<IActionResult> CheckUsername(string username)
    {
        if (string.IsNullOrWhiteSpace(username))
            throw new ValidationException("El nombre de usuario es obligatorio.");

        User? existingUser = await datebase.UserRepository
            .GetByUserNameAsync(username.Trim());

        return Ok(new ResponseDTO<CheckUsernameResponse>
        {
            Success = true,
            Message = "OK",
            Code = (int)HttpStatusCode.OK,
            Payload = new CheckUsernameResponse
            {
                Available = existingUser == null
            }
        });
    }

    // GET /api/user/get-me
    [HttpGet("get-me")]
    [Authorize]
    public async Task<IActionResult> GetMe()
    {
        User user = await getAuthenticatedUser();

        return Ok(new ResponseDTO<UserResponse>
        {
            Success = true,
            Message = "OK",
            Code = (int)HttpStatusCode.OK,
            Payload = mapToResponse(user)
        });
    }

    // PUT /api/user/update-me
    [HttpPut("update-me")]
    [Authorize]
    public async Task<IActionResult> UpdateMe(
        [FromBody] UpdateUserRequest request)
    {
        User user = await getAuthenticatedUser();

        if (!string.IsNullOrWhiteSpace(request.Username))
        {
            string username = request.Username.Trim();

            if (username != user.UserName)
            {
                User? existingUser = await datebase.UserRepository
                    .GetByUserNameAsync(username);

                if (existingUser != null)
                    throw new BusinessConflictException(
                        "El nombre de usuario ya está en uso.");

                user.UserName = username;
            }
        }

        if (!string.IsNullOrWhiteSpace(request.Email))
        {
            string newEmail = request.Email.Trim().ToLowerInvariant();

            if (newEmail != user.Email.ToLowerInvariant())
            {
                User? existingEmail = await datebase.UserRepository
                    .GetByEmailAsync(newEmail);

                if (existingEmail != null)
                    throw new BusinessConflictException(
                        "El email ya está en uso.");

                user.Email = newEmail;
            }
        }

        await datebase.UserRepository.Update(user);
        await datebase.SaveChangesAsync();

        return Ok(new ResponseDTO<UserResponse>
        {
            Success = true,
            Message = "Perfil actualizado.",
            Code = (int)HttpStatusCode.OK,
            Payload = mapToResponse(user)
        });
    }

    // DELETE /api/user/delete-me
    [HttpDelete("delete-me")]
    [Authorize]
    public async Task<IActionResult> DeleteMe()
    {
        User user = await getAuthenticatedUser();

        user.IsDeleted = true;
        user.ClearRefreshToken();

        await datebase.UserRepository.Update(user);
        await datebase.SaveChangesAsync();

        return Ok(new ResponseDTO<object>
        {
            Success = true,
            Message = "Cuenta eliminada.",
            Code = (int)HttpStatusCode.OK,
            Payload = null
        });
    }

    // GET /api/user?page=1&size=10
    [HttpGet]
    [Authorize]
    public async Task<IActionResult> GetAll(
        [FromQuery] int page = 1,
        [FromQuery] int size = 10)
    {
        if (page < 1 || size < 1)
            throw new ValidationException(
                "La página y el tamaño deben ser mayores que cero.");

        IEnumerable<User> users = await datebase.UserRepository
            .GetAllAsync(page, size);

        IEnumerable<UserResponse> response = users.Select(mapToResponse);

        return Ok(new ResponseDTO<IEnumerable<UserResponse>>
        {
            Success = true,
            Message = "OK",
            Code = (int)HttpStatusCode.OK,
            Payload = response
        });
    }

    // GET /api/user/{id}
    [HttpGet("{id:long}")]
    [Authorize]
    public async Task<IActionResult> GetById(long id)
    {
        long currentUserId = getAuthenticatedUserId();

        User? user = await datebase.UserRepository.GetByIdAsync(id);

        if (user == null)
            throw new BusinessNotFoundException("Usuario no encontrado.");

        bool isFollowing = await datebase.FollowRepository
            .ExistsAsync(currentUserId, id);

        UserResponse response = mapToResponse(user);
        response.IsFollowing = isFollowing;

        return Ok(new ResponseDTO<UserResponse>
        {
            Success = true,
            Message = "OK",
            Code = (int)HttpStatusCode.OK,
            Payload = response
        });
    }

    // DELETE /api/user/{id}
    // Sin roles en la entidad User, solo se permite eliminar la propia cuenta.
    [HttpDelete("{id:long}")]
    [Authorize]
    public async Task<IActionResult> Delete(long id)
    {
        long currentUserId = getAuthenticatedUserId();

        if (currentUserId != id)
            return Forbid();

        User? user = await datebase.UserRepository.GetByIdAsync(id);

        if (user == null)
            throw new BusinessNotFoundException("Usuario no encontrado.");

        user.IsDeleted = true;
        user.ClearRefreshToken();

        await datebase.UserRepository.Update(user);
        await datebase.SaveChangesAsync();

        return Ok(new ResponseDTO<object>
        {
            Success = true,
            Message = "Usuario eliminado.",
            Code = (int)HttpStatusCode.OK,
            Payload = null
        });
    }

    private async Task validateUser(CreateUserRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
            throw new ValidationException("El nombre no puede estar vacío.");

        if (string.IsNullOrWhiteSpace(request.LastName))
            throw new ValidationException("El apellido no puede estar vacío.");

        if (string.IsNullOrWhiteSpace(request.Email))
            throw new ValidationException("El email no puede estar vacío.");

        if (string.IsNullOrWhiteSpace(request.Username))
            throw new ValidationException(
                "El nombre de usuario no puede estar vacío.");

        if (string.IsNullOrWhiteSpace(request.Password))
            throw new ValidationException("La contraseña no puede estar vacía.");

        string username = request.Username.Trim();
        string email = request.Email.Trim().ToLowerInvariant();

        User? existingUsername = await datebase.UserRepository
            .GetByUserNameAsync(username);

        if (existingUsername != null)
            throw new BusinessConflictException(
                "El nombre de usuario ya está en uso.");

        User? existingEmail = await datebase.UserRepository
            .GetByEmailAsync(email);

        if (existingEmail != null)
            throw new BusinessConflictException("El email ya está en uso.");

        ValidatePassword(request.Password);
    }

    private async Task<User> validateCredentials(LoginRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Username))
            throw new InvalidCredentialsException(
                "El nombre de usuario es obligatorio.");

        if (string.IsNullOrWhiteSpace(request.Password))
            throw new InvalidCredentialsException(
                "La contraseña es obligatoria.");

        User? user = await datebase.UserRepository
            .GetByUserNameAsync(request.Username.Trim());

        if (user == null || user.IsDeleted ||
            !user.IsPassword(request.Password))
        {
            throw new InvalidCredentialsException(
                "Nombre de usuario o contraseña incorrectos.");
        }

        return user;
    }

    private async Task<User> getAuthenticatedUser()
    {
        long userId = getAuthenticatedUserId();

        User? user = await datebase.UserRepository.GetByIdAsync(userId);

        if (user == null || user.IsDeleted)
            throw new BusinessNotFoundException("Usuario no encontrado.");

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

    private async Task<Image?> triggerImage(CreateUserRequest request)
    {
        if (request.file == null || request.file.Length == 0)
            return null;

        await using var stream = request.file.OpenReadStream();
        using var memoryStream = new MemoryStream();

        await stream.CopyToAsync(memoryStream);

        byte[] fileData = memoryStream.ToArray();
        string fileName = request.file.FileName;

        FileStorageService storage = new FileStorageService(env);

        return await storage.SaveImageAsync(fileData, fileName);
    }

    private async Task deleteOldImageIfExists(Image? oldImage)
    {
        if (oldImage == null)
            return;

        await datebase.ImageRepository.Delete(oldImage);
        await datebase.SaveChangesAsync();

        FileStorageService storage = new FileStorageService(env);
        await storage.DeleteFileAsync(oldImage.StoragePath);
    }

    private static User createUser(CreateUserRequest request, Image? image)
    {
        User user = new User
        {
            Name = request.Name.Trim(),
            LastName = request.LastName.Trim(),
            Email = request.Email.Trim().ToLowerInvariant(),
            UserName = request.Username.Trim(),
            Image = image
        };

        user.SetPassword(request.Password);

        return user;
    }

    private static void ValidatePassword(string password)
    {
        Regex regex = new Regex(
            @"^(?=.*[a-z])(?=.*[A-Z])(?=.*\d).{8,}$");

        if (!regex.IsMatch(password))
        {
            throw new ValidationException(
                "La contraseña debe tener mínimo 8 caracteres, " +
                "1 mayúscula, 1 minúscula y 1 número.");
        }
    }

    private static UserResponse mapToResponse(User user)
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

    [HttpGet("search")]
[Authorize(Roles = "Admin")]
public async Task<IActionResult> Search(
    [FromQuery] string query)
{
    if (string.IsNullOrWhiteSpace(query))
        throw new ValidationException(
            "Ingresá un ID, nombre o username.");

    IEnumerable<User> users =
        await datebase.UserRepository.SearchAsync(query, 20);

    return Ok(new ResponseDTO<IEnumerable<UserResponse>>
    {
        Success = true,
        Message = "Usuarios encontrados.",
        Code = 200,
        Payload = users.Select(mapToResponse)
    });
}
}
