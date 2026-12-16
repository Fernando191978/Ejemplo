using Ejemplo.Domain.Auth;

namespace Ejemplo.Domain.Post;

public class Comment
{
    private long id;
    public long Id { get => id; set => id = value; }

    private string content = string.Empty;
    public string Content { get => content; set => content = value; }

    private DateTime createdAt = DateTime.UtcNow;
    public DateTime CreatedAt { get => createdAt; set => createdAt = value; }

    private User? user;
    public virtual User? User { get => user; set => user = value; }

    private Post? post;
    public virtual Post? Post { get => post; set => post = value; }
}