using Ejemplo.DAL.EntityFramework;
using Ejemplo.DAL.interfaces.Post;
using Microsoft.EntityFrameworkCore;
using ReactionEntity = Ejemplo.Domain.Post.Reaction;
using ReactionTypeEntity = Ejemplo.Domain.Post.ReactionType;

namespace Ejemplo.DAL.EntityFramework.Post;

public class EFReactionRepository : IReactionRepository
{
    private readonly EjemploDbContext dbContext;

    public EFReactionRepository(EjemploDbContext context)
    {
        dbContext = context;
    }

    public async Task<ReactionEntity?> GetByUserAndPostAsync(
        long userId,
        long postId)
    {
        return await dbContext.Reactions
            .Include(reaction => reaction.ReactionType)
            .FirstOrDefaultAsync(reaction =>
                reaction.UserId == userId &&
                reaction.PostId == postId);
    }

    public async Task<ReactionTypeEntity?> GetReactionTypeByIdAsync(
        int reactionTypeId)
    {
        return await dbContext.ReactionTypes
            .FirstOrDefaultAsync(type => type.Id == reactionTypeId);
    }

    public async Task<int> CountByPostAndTypeAsync(
        long postId,
        int reactionTypeId)
    {
        return await dbContext.Reactions.CountAsync(reaction =>
            reaction.PostId == postId &&
            reaction.ReactionTypeId == reactionTypeId);
    }

    public async Task AddAsync(ReactionEntity reaction)
    {
        await dbContext.Reactions.AddAsync(reaction);
    }

    public Task DeleteAsync(ReactionEntity reaction)
    {
        if (dbContext.Entry(reaction).State == EntityState.Detached)
            dbContext.Reactions.Attach(reaction);

        dbContext.Reactions.Remove(reaction);

        return Task.CompletedTask;
    }
}