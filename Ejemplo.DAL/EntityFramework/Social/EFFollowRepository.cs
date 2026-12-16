using Ejemplo.DAL.EntityFramework;
using Ejemplo.DAL.interfaces.Social;
using Ejemplo.Domain.Social;
using Microsoft.EntityFrameworkCore;

namespace Ejemplo.DAL.EntityFramework.Social;

public class EFFollowRepository : IFollowRepository
{
    private readonly EjemploDbContext dbContext;

    public EFFollowRepository(EjemploDbContext context)
    {
        dbContext = context;
    }

    public async Task<bool> ExistsAsync(
        long followerId,
        long followingId)
    {
        return await dbContext.Follows.AnyAsync(follow =>
            follow.Follower != null &&
            follow.Follower.Id == followerId &&
            follow.Following != null &&
            follow.Following.Id == followingId);
    }

    public async Task<IEnumerable<long>> GetFollowingIdsAsync(
        long followerId)
    {
        return await dbContext.Follows
            .Where(follow =>
                follow.Follower != null &&
                follow.Follower.Id == followerId &&
                follow.Following != null)
            .Select(follow => follow.Following!.Id)
            .ToListAsync();
    }

    public async Task AddAsync(Follow follow)
    {
        await dbContext.Follows.AddAsync(follow);
    }

    public async Task DeleteAsync(
        long followerId,
        long followingId)
    {
        Follow? follow = await dbContext.Follows
            .FirstOrDefaultAsync(f =>
                f.Follower != null &&
                f.Follower.Id == followerId &&
                f.Following != null &&
                f.Following.Id == followingId);

        if (follow != null)
            dbContext.Follows.Remove(follow);
    }
}