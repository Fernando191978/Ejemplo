using Ejemplo.DAL.interfaces;
using Ejemplo.DAL.interfaces.Auth;
using Ejemplo.DAL.interfaces.FileSystem;
using Ejemplo.DAL.interfaces.Post;
using Ejemplo.DAL.interfaces.Security;
using Ejemplo.DAL.interfaces.Social;

using Ejemplo.DAL.EntityFramework.Auth;
using Ejemplo.DAL.EntityFramework.FileSystem;
using Ejemplo.DAL.EntityFramework.Post;
using Ejemplo.DAL.EntityFramework.Security;
using Ejemplo.DAL.EntityFramework.Social;

namespace Ejemplo.DAL.EntityFramework;

public class EFUnitOfWork(EjemploDbContext context) : IUnitOfWork
{
    private readonly EjemploDbContext _context = context;

    private IUserRepository? userRepository;

    public IUserRepository UserRepository
    {
        get
        {
            if (userRepository is null)
                userRepository = new EFUserRepository(_context);

            return userRepository;
        }
    }

    private IFileRepository? fileRepository;

    public IFileRepository FileRepository
    {
        get
        {
            if (fileRepository is null)
                fileRepository = new EFFileRepository(_context);

            return fileRepository;
        }
    }

    private IImageRepository? imageRepository;

    public IImageRepository ImageRepository
    {
        get
        {
            if (imageRepository is null)
                imageRepository = new EFImageRepository(_context);

            return imageRepository;
        }
    }

    private IPostRepository? postRepository;

    public IPostRepository PostRepository
    {
        get
        {
            if (postRepository is null)
                postRepository = new EFPostRepository(_context);

            return postRepository;
        }
    }

    private ICommentRepository? commentRepository;

    public ICommentRepository CommentRepository
    {
        get
        {
            if (commentRepository is null)
                commentRepository = new EFCommentRepository(_context);

            return commentRepository;
        }
    }

    private IReactionRepository? reactionRepository;

    public IReactionRepository ReactionRepository
    {
        get
        {
            if (reactionRepository is null)
                reactionRepository = new EFReactionRepository(_context);

            return reactionRepository;
        }
    }

    private IFollowRepository? followRepository;

    public IFollowRepository FollowRepository
    {
        get
        {
            if (followRepository is null)
                followRepository = new EFFollowRepository(_context);

            return followRepository;
        }
    }

    private IBanRepository? banRepository;

    public IBanRepository BanRepository
    {
        get
        {
            if (banRepository is null)
                banRepository = new EFBanRepository(_context);

            return banRepository;
        }
    }

    public IFileRepository Files => FileRepository;

    public Task<int> SaveChangesAsync(
        CancellationToken cancellationToken = default)
    {
        return _context.SaveChangesAsync(cancellationToken);
    }

    public void Dispose()
    {
        _context.Dispose();
    }
}