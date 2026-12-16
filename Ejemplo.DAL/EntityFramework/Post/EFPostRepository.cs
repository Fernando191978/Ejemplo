using Ejemplo.DAL.EntityFramework;
using Ejemplo.DAL.interfaces.Post;
using Microsoft.EntityFrameworkCore;
using PostEntity = Ejemplo.Domain.Post.Post;

namespace Ejemplo.DAL.EntityFramework.Post;

public class EFPostRepository : IPostRepository
{
    private readonly EjemploDbContext dbContext;

    public EFPostRepository(EjemploDbContext context)
    {
        dbContext = context;
    }

    public async Task<PostEntity?> GetByIdAsync(long id)
    {
        return await getPostsWithRelations()
            .FirstOrDefaultAsync(post => post.Id == id);
    }

    public async Task<IEnumerable<PostEntity>> GetAllAsync(
        int page,
        int size)
    {
        return await getPostsWithRelations()
            .AsNoTracking()
            .OrderByDescending(post => post.Id)
            .Skip((page - 1) * size)
            .Take(size)
            .ToListAsync();
    }

    public async Task<IEnumerable<PostEntity>> GetByUserIdAsync(
        long userId,
        int page,
        int size)
    {
        return await getPostsWithRelations()
            .AsNoTracking()
            .Where(post => post.User != null && post.User.Id == userId)
            .OrderByDescending(post => post.Id)
            .Skip((page - 1) * size)
            .Take(size)
            .ToListAsync();
    }

    public async Task<bool> Create(PostEntity post)
    {
        await dbContext.Posts.AddAsync(post);
        return true;
    }

    public Task Update(PostEntity post)
    {
        if (dbContext.Entry(post).State == EntityState.Detached)
            dbContext.Posts.Attach(post);

        dbContext.Entry(post).State = EntityState.Modified;

        return Task.CompletedTask;
    }

    public Task Delete(PostEntity post)
    {
        if (dbContext.Entry(post).State == EntityState.Detached)
            dbContext.Posts.Attach(post);

        dbContext.Posts.Remove(post);

        return Task.CompletedTask;
    }

    private IQueryable<PostEntity> getPostsWithRelations()
    {
        return dbContext.Posts
            .Include(post => post.User)
                .ThenInclude(user => user!.Image)
            .Include(post => post.File);
    }
}