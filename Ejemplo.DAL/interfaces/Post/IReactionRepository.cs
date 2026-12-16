using ReactionEntity = Ejemplo.Domain.Post.Reaction;
using ReactionTypeEntity = Ejemplo.Domain.Post.ReactionType;

namespace Ejemplo.DAL.interfaces.Post;

public interface IReactionRepository
{
    Task<ReactionEntity?> GetByUserAndPostAsync(
        long userId,
        long postId);

    Task<ReactionTypeEntity?> GetReactionTypeByIdAsync(int reactionTypeId);

    Task<int> CountByPostAndTypeAsync(
        long postId,
        int reactionTypeId);

    Task AddAsync(ReactionEntity reaction);

    Task DeleteAsync(ReactionEntity reaction);
}