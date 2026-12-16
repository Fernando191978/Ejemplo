using System.Security.Claims;
using Ejemplo.API.Utils;
using Ejemplo.DAL.interfaces;
using Ejemplo.Domain.Auth;
using Ejemplo.Domain.Social;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ejemplo.API.Controllers.Social;

[ApiController]
[Route("api/follow")]
[Authorize]
public class FollowController : ControllerBase
{
    private readonly IUnitOfWork database;

    public FollowController(IUnitOfWork database)
    {
        this.database = database;
    }

    // POST /api/follow/{userId}
    [HttpPost("{userId:long}")]
    public async Task<IActionResult> FollowUser(long userId)
    {
        long followerId = getAuthenticatedUserId();

        if (followerId == userId)
        {
            return BadRequest(new ResponseDTO<object>
            {
                Success = false,
                Message = "No podés seguirte a vos mismo.",
                Code = StatusCodes.Status400BadRequest,
                Payload = null
            });
        }

        User? follower = await database.UserRepository.GetByIdAsync(followerId);
        User? userToFollow = await database.UserRepository.GetByIdAsync(userId);

        if (follower == null || userToFollow == null)
        {
            return NotFound(new ResponseDTO<object>
            {
                Success = false,
                Message = "Usuario no encontrado.",
                Code = StatusCodes.Status404NotFound,
                Payload = null
            });
        }

        bool alreadyFollowing = await database.FollowRepository
            .ExistsAsync(followerId, userId);

        if (alreadyFollowing)
        {
            return Conflict(new ResponseDTO<object>
            {
                Success = false,
                Message = "Ya estás siguiendo a este usuario.",
                Code = StatusCodes.Status409Conflict,
                Payload = null
            });
        }

        Follow follow = new Follow
        {
            Follower = follower,
            Following = userToFollow
        };

        await database.FollowRepository.AddAsync(follow);
        await database.SaveChangesAsync();

        return Ok(new ResponseDTO<object>
        {
            Success = true,
            Message = "Ahora seguís a este usuario.",
            Code = StatusCodes.Status200OK,
            Payload = new
            {
                followerId,
                followingId = userId
            }
        });
    }

    // DELETE /api/follow/{userId}
    [HttpDelete("{userId:long}")]
    public async Task<IActionResult> UnfollowUser(long userId)
    {
        long followerId = getAuthenticatedUserId();

        bool isFollowing = await database.FollowRepository
            .ExistsAsync(followerId, userId);

        if (!isFollowing)
        {
            return NotFound(new ResponseDTO<object>
            {
                Success = false,
                Message = "No seguís a este usuario.",
                Code = StatusCodes.Status404NotFound,
                Payload = null
            });
        }

        await database.FollowRepository.DeleteAsync(followerId, userId);
        await database.SaveChangesAsync();

        return Ok(new ResponseDTO<object>
        {
            Success = true,
            Message = "Dejaste de seguir a este usuario.",
            Code = StatusCodes.Status200OK,
            Payload = new
            {
                followerId,
                followingId = userId
            }
        });
    }

    // GET /api/follow/following
    [HttpGet("following")]
    public async Task<IActionResult> GetFollowingIds()
    {
        long followerId = getAuthenticatedUserId();

        IEnumerable<long> followingIds = await database.FollowRepository
            .GetFollowingIdsAsync(followerId);

        return Ok(new ResponseDTO<IEnumerable<long>>
        {
            Success = true,
            Message = "OK",
            Code = StatusCodes.Status200OK,
            Payload = followingIds
        });
    }

    private long getAuthenticatedUserId()
    {
        string? userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (!long.TryParse(userIdClaim, out long userId))
        {
            throw new UnauthorizedAccessException(
                "No se pudo identificar al usuario autenticado.");
        }

        return userId;
    }
}