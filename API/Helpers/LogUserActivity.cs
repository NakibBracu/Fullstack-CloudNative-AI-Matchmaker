using API.Data;
using API.Extensions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace API.Helpers;

public class LogUserActivity : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var resultContext = await next();

        if (context.HttpContext.User.Identity?.IsAuthenticated != true) return;

        // ADD THIS: Safely check if the claim actually exists in the token before calling GetMemberId()
        var userIdClaim = context.HttpContext.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userIdClaim)) return;

        var memberId = context.HttpContext.User.GetMemberId();

        var dbContext = resultContext.HttpContext.RequestServices.GetService<AppDbContext>();

        await dbContext!.Members
        .Where(x => x.Id == memberId)
        .ExecuteUpdateAsync(setters => setters
            .SetProperty(m => m.LastActive, DateTime.UtcNow)
        );
    }
}
