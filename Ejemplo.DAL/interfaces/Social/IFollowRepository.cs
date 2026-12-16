using Ejemplo.Domain.Social;

namespace Ejemplo.DAL.interfaces.Social;

public interface IFollowRepository
{
    Task<bool> ExistsAsync(long followerId, long followingId);

    Task<IEnumerable<long>> GetFollowingIdsAsync(long followerId);

    Task AddAsync(Follow follow);

    Task DeleteAsync(long followerId, long followingId);
}