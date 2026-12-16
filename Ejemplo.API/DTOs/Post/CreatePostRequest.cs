using Microsoft.AspNetCore.Http;

namespace Ejemplo.API.DTOs.Post;

public class CreatePostRequest
{
    public string Body { get; set; } = string.Empty;

    public IFormFile? File { get; set; }
}