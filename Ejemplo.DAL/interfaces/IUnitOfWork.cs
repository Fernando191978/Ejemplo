using Ejemplo.DAL.interfaces.Auth;
using Ejemplo.DAL.interfaces.FileSystem;
using Ejemplo.DAL.interfaces.Post;
using Ejemplo.DAL.interfaces.Security;
using Ejemplo.DAL.interfaces.Social;

namespace Ejemplo.DAL.interfaces;

public interface IUnitOfWork : IDisposable
{
    Task<int> SaveChangesAsync(
        CancellationToken cancellationToken = default);

    IUserRepository UserRepository { get; }

    IFileRepository FileRepository { get; }

    IImageRepository ImageRepository { get; }

    IPostRepository PostRepository { get; }

    ICommentRepository CommentRepository { get; }

    IReactionRepository ReactionRepository { get; }

    IFollowRepository FollowRepository { get; }

    IBanRepository BanRepository { get; }

    IFileRepository Files { get; }
}