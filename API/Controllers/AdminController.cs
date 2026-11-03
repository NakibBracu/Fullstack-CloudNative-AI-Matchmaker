using API.Data;
using API.DTOs;
using API.Entities;
using API.Extensions;
using API.Helpers;
using API.Interfaces;
using API.SignalR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class AdminController(UserManager<AppUser> userManager, IUnitOfWork uow) : BaseApiController
    {
        [Authorize(Policy = "RequireAdminRole")]
        [HttpGet("users-with-roles")]
        public async Task<ActionResult> GetUsersWithRoles()
        {
            var users = await userManager.Users
        .Include(u => u.Member)
        .ToListAsync();

            var userList = new List<UserDto>();

            foreach (var user in users)
            {
                // Call the NEW method we created, NOT ToDto
                var mappedUser = await user.ToAdminListDto(userManager);
                userList.Add(mappedUser);
            }

            return Ok(userList);
        }

        [Authorize(Policy = "RequireAdminRole")]
        [HttpPut("edit-roles/{userId}")]
        public async Task<ActionResult<IList<string>>> EditRoles(string userId, [FromQuery] string roles)
        {
            if (string.IsNullOrEmpty(roles)) return BadRequest("You must select at least one role");

            var user = await userManager.FindByIdAsync(userId);
            if (user == null) return NotFound("User not found");

            var selectedRoles = roles.Split(",").ToArray();
            var userRoles = await userManager.GetRolesAsync(user);

            var result = await userManager.AddToRolesAsync(user, selectedRoles.Except(userRoles));
            if (!result.Succeeded) return BadRequest("Failed to add roles");

            result = await userManager.RemoveFromRolesAsync(user, userRoles.Except(selectedRoles));
            if (!result.Succeeded) return BadRequest("Failed to remove roles");

            return Ok(await userManager.GetRolesAsync(user));
        }

        [Authorize(Policy = "ModeratePhotoRole")]
        [HttpGet("photos-to-moderate")] // http://localhost:5200/api/admin/photos-to-moderate
        public async Task<ActionResult<CursorPaginatedResult<PhotoForApprovalDto>>> GetPhotosForModeration(
            [FromQuery] PhotoModerationParams cursorParams)
        {
            var result = await uow.MemberRepository.GetUnapprovedPhotosAsync(cursorParams);

            // Unlike offset pagination where we add pagination metadata to the Response headers,
            // with cursor pagination, we usually just return the wrapper object directly in the body.
            return Ok(result);
        }

        // Controllers/AdminController.cs
        [Authorize(Policy = "RequireAdminRole")]
        [HttpGet("user-summary")]
        public async Task<ActionResult<CursorPaginatedResult<AdminUserSummary>>> GetUserSummary([FromQuery] AdminDashboardParams p)
        {
            var result = await uow.MemberRepository.GetAdminDashboardDataAsync(p);
            return Ok(result);
        }


        // Controllers/AdminController.cs
        [Authorize(Policy = "RequireAdminRole")]
        [HttpGet("stats")]
        public async Task<ActionResult<AdminStatsDto>> GetDashboardStats(
            [FromServices] PresenceTracker presenceTracker,
            [FromQuery] string? startDate = null,
            [FromQuery] string? endDate = null)
        {
            var stats = await uow.MemberRepository.GetDashboardStatsAsync(startDate, endDate);

            var onlineUsers = await presenceTracker.GetOnlineUsers();
            stats.OnlineUsers = onlineUsers.Length;
            stats.OfflineUsers = stats.TotalUsers - stats.OnlineUsers;

            if (stats.OfflineUsers < 0) stats.OfflineUsers = 0;

            return Ok(stats);
        }




    }
}
