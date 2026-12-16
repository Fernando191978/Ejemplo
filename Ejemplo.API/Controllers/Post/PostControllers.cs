using System.Net;
using System.Security.Claims;
using Ejemplo.API.DTOs.Post;
using Ejemplo.API.Utils;
using Ejemplo.DAL.interfaces;
using Ejemplo.Domain.Auth;
using Ejemplo.Domain.Exceptions;
using Ejemplo.Domain.FileSystem;
using PostEntity = Ejemplo.Domain.Post.Post;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ejemplo.API.Controllers.Post;

[ApiController]
[Route("api/post")]
[Authorize]
public class PostController : ControllerBase
{
    private readonly IUnitOfWork database;
    private readonly IWebHostEnvironment env;

    public PostController(IUnitOfWork database, IWebHostEnvironment env)
    {
        this.database = database;
        this.env = env;
    }

    // GET /api/post?page=1&size=10
    [HttpGet]
    public async Task<IActionResult> GetAll(
        [FromQuery] int page = 1,
        [FromQuery] int size = 10)
    {
        validatePagination(page, size);

        IEnumerable<PostEntity> posts = await database.PostRepository
            .GetAllAsync(page, size);

        IEnumerable<PostResponse> response = posts.Select(mapToResponse);

        return Ok(new ResponseDTO<IEnumerable<PostResponse>>
        {
            Success = true,
            Message = "OK",
            Code = (int)HttpStatusCode.OK,
            Payload = response
        });
    }

    // GET /api/post/user/5?page=1&size=10
    [HttpGet("user/{userId:long}")]
    public async Task<IActionResult> GetByUser(
        long userId,
        [FromQuery] int page = 1,
        [FromQuery] int size = 10)
    {
        validatePagination(page, size);

        User? user = await database.UserRepository.GetByIdAsync(userId);

        if (user == null || user.IsDeleted)
            throw new BusinessNotFoundException("Usuario no encontrado.");

        IEnumerable<PostEntity> posts = await database.PostRepository
            .GetByUserIdAsync(userId, page, size);

        IEnumerable<PostResponse> response = posts.Select(mapToResponse);

        return Ok(new ResponseDTO<IEnumerable<PostResponse>>
        {
            Success = true,
            Message = "OK",
            Code = (int)HttpStatusCode.OK,
            Payload = response
        });
    }

    // GET /api/post/12
    [HttpGet("{id:long}")]
    public async Task<IActionResult> GetById(long id)
    {
        PostEntity? post = await database.PostRepository.GetByIdAsync(id);

        if (post == null)
            throw new BusinessNotFoundException("Publicación no encontrada.");

        return Ok(new ResponseDTO<PostResponse>
        {
            Success = true,
            Message = "OK",
            Code = (int)HttpStatusCode.OK,
            Payload = mapToResponse(post)
        });
    }

    // POST /api/post
    [HttpPost]
    public async Task<IActionResult> Create(
        [FromForm] CreatePostRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Body))
            throw new ValidationException(
                "El contenido de la publicación es obligatorio.");

        User user = await getAuthenticatedUser();
        Image? image = await saveImage(request.File);

        if (image != null)
            await database.ImageRepository.Create(image);

        PostEntity post = new PostEntity
        {
            Body = request.Body.Trim(),
            User = user,
            File = image
        };

        bool created = await database.PostRepository.Create(post);

        if (!created)
            throw new BusinessConflictException(
                "No se pudo crear la publicación.");

        await database.SaveChangesAsync();

        return StatusCode(StatusCodes.Status201Created,
            new ResponseDTO<PostResponse>
            {
                Success = true,
                Message = "Publicación creada.",
                Code = StatusCodes.Status201Created,
                Payload = mapToResponse(post)
            });
    }

    // PUT /api/post/12
    [HttpPut("{id:long}")]
    public async Task<IActionResult> Update(
        long id,
        [FromForm] UpdatePostRequest request)
    {
        PostEntity? post = await database.PostRepository.GetByIdAsync(id);

        if (post == null)
            throw new BusinessNotFoundException("Publicación no encontrada.");

        long userId = getAuthenticatedUserId();

        if (post.User == null || post.User.Id != userId)
            return Forbid();

        if (request.Body == null && request.File == null)
            throw new ValidationException(
                "Tenés que enviar contenido o una imagen para actualizar.");

        if (request.Body != null)
        {
            if (string.IsNullOrWhiteSpace(request.Body))
                throw new ValidationException(
                    "El contenido no puede quedar vacío.");

            post.Body = request.Body.Trim();
        }

        Image? oldImage = post.File as Image;

        if (request.File != null)
        {
            Image? newImage = await saveImage(request.File);

            if (newImage != null)
            {
                await database.ImageRepository.Create(newImage);
                post.File = newImage;
            }
        }

        await database.PostRepository.Update(post);
        await database.SaveChangesAsync();

        if (request.File != null && oldImage != null)
            await deleteImage(oldImage);

        return Ok(new ResponseDTO<PostResponse>
        {
            Success = true,
            Message = "Publicación actualizada.",
            Code = (int)HttpStatusCode.OK,
            Payload = mapToResponse(post)
        });
    }

    // DELETE /api/post/12
    [HttpDelete("{id:long}")]
    public async Task<IActionResult> Delete(long id)
    {
        PostEntity? post = await database.PostRepository.GetByIdAsync(id);

        if (post == null)
            throw new BusinessNotFoundException("Publicación no encontrada.");

        long userId = getAuthenticatedUserId();

        if (post.User == null || post.User.Id != userId)
            return Forbid();

        Image? image = post.File as Image;

        await database.PostRepository.Delete(post);
        await database.SaveChangesAsync();

        if (image != null)
            await deleteImage(image);

        return Ok(new ResponseDTO<object>
        {
            Success = true,
            Message = "Publicación eliminada.",
            Code = (int)HttpStatusCode.OK,
            Payload = null
        });
    }

    private async Task<User> getAuthenticatedUser()
    {
        long userId = getAuthenticatedUserId();

        User? user = await database.UserRepository.GetByIdAsync(userId);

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

    private async Task<Image?> saveImage(IFormFile? file)
    {
        if (file == null || file.Length == 0)
            return null;

        await using var stream = file.OpenReadStream();
        using var memoryStream = new MemoryStream();

        await stream.CopyToAsync(memoryStream);

        FileStorageService storage = new FileStorageService(env);

        return await storage.SaveImageAsync(
            memoryStream.ToArray(),
            file.FileName);
    }

    private async Task deleteImage(Image image)
    {
        await database.ImageRepository.Delete(image);
        await database.SaveChangesAsync();

        FileStorageService storage = new FileStorageService(env);
        await storage.DeleteFileAsync(image.StoragePath);
    }

    private static PostResponse mapToResponse(PostEntity post)
    {
        Image? image = post.File as Image;

        return new PostResponse
        {
            Id = post.Id,
            Body = post.Body,
            UserId = post.User?.Id ?? 0,
            Username = post.User?.UserName ?? string.Empty,
            AvatarUrl = post.User?.GetAvatarUrl(),
            FileUrl = image?.ImageUrl()
        };
    }

    private static void validatePagination(int page, int size)
    {
        if (page < 1 || size < 1)
            throw new ValidationException(
                "La página y el tamaño deben ser mayores que cero.");
    }
}