using Ejemplo.Domain.Auth;
using Ejemplo.Domain.FileSystem;
using Ejemplo.Domain.Post;
using Ejemplo.Domain.Security;
using Ejemplo.Domain.Social;
using Microsoft.EntityFrameworkCore;
using ReactionEntity = Ejemplo.Domain.Post.Reaction;
using ReactionTypeEntity = Ejemplo.Domain.Post.ReactionType;

namespace Ejemplo.DAL.EntityFramework;

public class EjemploDbContext(
    DbContextOptions<EjemploDbContext> options)
    : DbContext(options)
{
    public DbSet<User> Users => Set<User>();

    public DbSet<Ejemplo.Domain.Post.Post> Posts =>
        Set<Ejemplo.Domain.Post.Post>();

    public DbSet<Image> Images => Set<Image>();

    public DbSet<Follow> Follows => Set<Follow>();

    public DbSet<Ejemplo.Domain.FileSystem.File> Files =>
        Set<Ejemplo.Domain.FileSystem.File>();

    public DbSet<Comment> Comments => Set<Comment>();

    public DbSet<ReactionEntity> Reactions => Set<ReactionEntity>();

    public DbSet<ReactionTypeEntity> ReactionTypes =>
        Set<ReactionTypeEntity>();

    public DbSet<Ban> Bans => Set<Ban>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Comment>(entity =>
        {
            entity.HasKey(comment => comment.Id);

            entity.Property(comment => comment.Content)
                .IsRequired();

            entity.HasOne(comment => comment.User)
                .WithMany()
                .HasForeignKey("UserId")
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(comment => comment.Post)
                .WithMany()
                .HasForeignKey("PostId")
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ReactionEntity>(entity =>
        {
            entity.HasKey(reaction => reaction.Id);

            entity.HasIndex(reaction => new
            {
                reaction.UserId,
                reaction.PostId
            }).IsUnique();

            entity.HasOne(reaction => reaction.User)
                .WithMany()
                .HasForeignKey(reaction => reaction.UserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(reaction => reaction.Post)
                .WithMany()
                .HasForeignKey(reaction => reaction.PostId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(reaction => reaction.ReactionType)
                .WithMany(type => type.Reactions)
                .HasForeignKey(reaction => reaction.ReactionTypeId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ReactionTypeEntity>().HasData(
            new ReactionTypeEntity { Id = 1, Name = "Like" },
            new ReactionTypeEntity { Id = 2, Name = "Dislike" }
        );

        modelBuilder.Entity<Ban>(entity =>
        {
            entity.HasKey(ban => ban.Id);

            entity.Property(ban => ban.Reason)
                .IsRequired()
                .HasMaxLength(500);

            entity.HasOne(ban => ban.User)
                .WithMany()
                .HasForeignKey(ban => ban.UserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(ban => ban.UserId);
        });
    }
}