using System.Net;
using System.Security.Claims;
using Ejemplo.API.DTOs.Post;
using Ejemplo.API.Utils;
using Ejemplo.DAL.interfaces;
using Ejemplo.Domain.Auth;
using Ejemplo.Domain.Exceptions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ReactionEntity = Ejemplo.Domain.Post.Reaction;

namespace Ejemplo.API.Controllers.Post;

[ApiController]
[Route("api/post/{postId:long}/reaction")]
[Authorize]
public class ReactionController : ControllerBase
{
    private readonly IUnitOfWork database;

    public ReactionController(IUnitOfWork database)
    {
        this.database = database;
    }

    // GET /api/post/{postId}/reaction
    [HttpGet]
    public async Task<IActionResult> Get(long postId)
    {
        await getPost(postId);

        long userId = getAuthenticatedUserId();
        PostReactionResponse response = await createResponse(postId, userId);

        return Ok(new ResponseDTO<PostReactionResponse>
        {
            Success = true,
            Message = "OK",
            Code = (int)HttpStatusCode.OK,
            Payload = response
        });
    }

    // PUT /api/post/{postId}/reaction
    [HttpPut]
    public async Task<IActionResult> SetReaction(
        long postId,
        [FromBody] SetReactionRequest request)
    {
        var post = await getPost(postId);
        long userId = getAuthenticatedUserId();

        User? user = await database.UserRepository.GetByIdAsync(userId);

        if (user == null || user.IsDeleted)
            throw new BusinessNotFoundException("Usuario no encontrado.");

        var reactionType = await database.ReactionRepository
            .GetReactionTypeByIdAsync(request.ReactionTypeId);

        if (reactionType == null)
            throw new ValidationException(
                "El tipo de reacción no es válido.");

        var existingReaction = await database.ReactionRepository
            .GetByUserAndPostAsync(userId, postId);

        if (existingReaction == null)
        {
            ReactionEntity reaction = new ReactionEntity
            {
                UserId = userId,
                PostId = postId,
                ReactionTypeId = reactionType.Id,
                User = user,
                Post = post,
                ReactionType = reactionType
            };

            await database.ReactionRepository.AddAsync(reaction);
        }
        else
        {
            existingReaction.ReactionTypeId = reactionType.Id;
            existingReaction.ReactionType = reactionType;
        }

        await database.SaveChangesAsync();

        PostReactionResponse response = await createResponse(postId, userId);

        return Ok(new ResponseDTO<PostReactionResponse>
        {
            Success = true,
            Message = "Reacción guardada.",
            Code = (int)HttpStatusCode.OK,
            Payload = response
        });
    }

    // DELETE /api/post/{postId}/reaction
    [HttpDelete]
    public async Task<IActionResult> DeleteReaction(long postId)
    {
        await getPost(postId);

        long userId = getAuthenticatedUserId();

        var reaction = await database.ReactionRepository
            .GetByUserAndPostAsync(userId, postId);

        if (reaction == null)
            throw new BusinessNotFoundException(
                "No tenés una reacción en esta publicación.");

        await database.ReactionRepository.DeleteAsync(reaction);
        await database.SaveChangesAsync();

        PostReactionResponse response = await createResponse(postId, userId);

        return Ok(new ResponseDTO<PostReactionResponse>
        {
            Success = true,
            Message = "Reacción eliminada.",
            Code = (int)HttpStatusCode.OK,
            Payload = response
        });
    }

    private async Task<Ejemplo.Domain.Post.Post> getPost(long postId)
    {
        var post = await database.PostRepository.GetByIdAsync(postId);

        if (post == null)
            throw new BusinessNotFoundException(
                "Publicación no encontrada.");

        return post;
    }

    private async Task<PostReactionResponse> createResponse(
        long postId,
        long userId)
    {
        var myReaction = await database.ReactionRepository
            .GetByUserAndPostAsync(userId, postId);

        return new PostReactionResponse
        {
            PostId = postId,
            Likes = await database.ReactionRepository
                .CountByPostAndTypeAsync(postId, 1),
            Dislikes = await database.ReactionRepository
                .CountByPostAndTypeAsync(postId, 2),
            MyReactionTypeId = myReaction?.ReactionTypeId,
            MyReactionTypeName = myReaction?.ReactionType?.Name
        };
    }

    private long getAuthenticatedUserId()
    {
        string? userIdClaim =
            User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (!long.TryParse(userIdClaim, out long userId))
            throw new UnauthorizedAccessException(
                "No se pudo identificar al usuario autenticado.");

        return userId;
    }
}