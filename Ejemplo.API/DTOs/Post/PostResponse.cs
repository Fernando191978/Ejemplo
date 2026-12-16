namespace Ejemplo.API.DTOs.Post;

public class PostResponse
{
    public long Id { get; set; }

    public string Body { get; set; } = string.Empty;

    public long UserId { get; set; }

    public string Username { get; set; } = string.Empty;

    public string? AvatarUrl { get; set; }

    public string? FileUrl { get; set; }
}