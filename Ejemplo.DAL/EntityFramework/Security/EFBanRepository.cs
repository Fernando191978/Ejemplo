using Ejemplo.DAL.interfaces.Security;
using Ejemplo.Domain.Security;
using Microsoft.EntityFrameworkCore;

namespace Ejemplo.DAL.EntityFramework.Security;

public class EFBanRepository : IBanRepository
{
    private readonly EjemploDbContext dbContext;

    public EFBanRepository(EjemploDbContext context)
    {
        dbContext = context;
    }

    public async Task<Ban?> GetByIdAsync(long id)
    {
        return await dbContext.Bans
            .Include(b => b.User)
            .FirstOrDefaultAsync(b => b.Id == id);
    }

    public async Task<Ban?> GetActiveByUserIdAsync(long userId)
    {
        DateTime now = DateTime.UtcNow;

        return await dbContext.Bans
            .Where(b =>
                b.UserId == userId &&
                b.RevokedAt == null &&
                b.BanDate <= now &&
                b.UnbanDate > now)
            .OrderByDescending(b => b.BanDate)
            .FirstOrDefaultAsync();
    }

    public async Task<IEnumerable<Ban>> GetByUserIdAsync(long userId)
    {
        return await dbContext.Bans
            .Where(b => b.UserId == userId)
            .OrderByDescending(b => b.BanDate)
            .ToListAsync();
    }

    public async Task AddAsync(Ban ban)
    {
        await dbContext.Bans.AddAsync(ban);
    }

    public Task Update(Ban ban)
    {
        dbContext.Bans.Update(ban);

        return Task.CompletedTask;
    }
}