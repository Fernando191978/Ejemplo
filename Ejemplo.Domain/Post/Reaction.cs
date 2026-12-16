using Ejemplo.Domain.Auth;

namespace Ejemplo.Domain.Post;

public class Reaction
{
    private long id;
    public long Id { get => id; set => id = value; }

    // Claves que vinculan la reacción con el usuario, el post y el tipo.
    public long UserId { get; set; }
    public long PostId { get; set; }
    public int ReactionTypeId { get; set; }

    public virtual User? User { get; set; }
    public virtual Post? Post { get; set; }
    public virtual ReactionType? ReactionType { get; set; }
}