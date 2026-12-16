using Microsoft.AspNetCore.Http;

namespace Ejemplo.API.DTOs.Post;

public class UpdatePostRequest
{
    public string? Body { get; set; }

    public IFormFile? File { get; set; }
}