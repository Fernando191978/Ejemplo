namespace Ejemplo.API.DTOs.Post;

public class PostReactionResponse
{
    public long PostId { get; set; }
    public int Likes { get; set; }
    public int Dislikes { get; set; }
    public int? MyReactionTypeId { get; set; }
    public string? MyReactionTypeName { get; set; }
}