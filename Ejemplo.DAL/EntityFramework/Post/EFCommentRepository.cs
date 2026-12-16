using Ejemplo.DAL.EntityFramework;
using Ejemplo.DAL.interfaces.Post;
using Microsoft.EntityFrameworkCore;
using CommentEntity = Ejemplo.Domain.Post.Comment;

namespace Ejemplo.DAL.EntityFramework.Post;

public class EFCommentRepository : ICommentRepository
{
    private readonly EjemploDbContext dbContext;

    public EFCommentRepository(EjemploDbContext context)
    {
        dbContext = context;
    }

    public async Task<CommentEntity?> GetByIdAsync(long id)
    {
        return await getCommentsWithRelations()
            .FirstOrDefaultAsync(comment => comment.Id == id);
    }

    public async Task<IEnumerable<CommentEntity>> GetByPostIdAsync(
        long postId,
        int page,
        int size)
    {
        return await getCommentsWithRelations()
            .AsNoTracking()
            .Where(comment =>
                comment.Post != null &&
                comment.Post.Id == postId)
            .OrderBy(comment => comment.CreatedAt)
            .ThenBy(comment => comment.Id)
            .Skip((page - 1) * size)
            .Take(size)
            .ToListAsync();
    }

    public async Task<bool> Create(CommentEntity comment)
    {
        await dbContext.Comments.AddAsync(comment);
        return true;
    }

    public Task Update(CommentEntity comment)
    {
        if (dbContext.Entry(comment).State == EntityState.Detached)
            dbContext.Comments.Attach(comment);

        dbContext.Entry(comment)
            .Property(comment => comment.Content)
            .IsModified = true;

        return Task.CompletedTask;
    }

    public Task Delete(CommentEntity comment)
    {
        if (dbContext.Entry(comment).State == EntityState.Detached)
            dbContext.Comments.Attach(comment);

        dbContext.Comments.Remove(comment);

        return Task.CompletedTask;
    }

    private IQueryable<CommentEntity> getCommentsWithRelations()
    {
        return dbContext.Comments
            .Include(comment => comment.User)
                .ThenInclude(user => user!.Image)
            .Include(comment => comment.Post);
    }
}