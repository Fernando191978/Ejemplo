using Ejemplo.Domain.Security;

namespace Ejemplo.DAL.interfaces.Security;

public interface IBanRepository
{
    Task<Ban?> GetByIdAsync(long id);

    Task<Ban?> GetActiveByUserIdAsync(long userId);

    Task<IEnumerable<Ban>> GetByUserIdAsync(long userId);

    Task AddAsync(Ban ban);

    Task Update(Ban ban);
}