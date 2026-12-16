namespace Ejemplo.Domain.Post;

public class ReactionType
{
    private int id;
    public int Id { get => id; set => id = value; }

    private string name = string.Empty;
    public string Name { get => name; set => name = value; }

    public virtual ICollection<Reaction> Reactions { get; set; }
        = new List<Reaction>();
}