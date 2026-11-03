using API.DTOs;
using API.Entities;
using API.Interfaces;
using Microsoft.AspNetCore.Identity;

namespace API.Extensions;

public static class AppUserExtensions
{
    //Here in static class we can't use dependency injection directly so we pass ITokenService as parameter to the method
    public static async Task<UserDto> ToDto(this AppUser user, ITokenService tokenService, UserManager<AppUser> userManager)
    {
        var roles = await userManager.GetRolesAsync(user);
        return new UserDto
        {
            Id = user.Id,
            DisplayName = user.DisplayName,
            Email = user.Email!,
            ImageUrl = user.ImageUrl,
            Token = await tokenService.CreateToken(user),
            TwoFactorEnabled = user.TwoFactorEnabled,
            // MAP THE VIP STATUS HERE
            // Note: Ensure your login/auth query includes .Include(x => x.Member) 
            // so that user.Member is not null when mapping!
            IsVideoCallEnabled = user.Member?.IsVideoCallEnabled ?? false,
            // POPULATE THE ROLES HERE:
            Roles = roles.ToList()
        };
    }

    public static async Task<UserDto> ToAdminListDto(this AppUser user, UserManager<AppUser> userManager)
    {
        var roles = await userManager.GetRolesAsync(user);
        return new UserDto
        {
            Id = user.Id,
            DisplayName = user.DisplayName,
            Email = user.Email!,
            ImageUrl = user.ImageUrl,
            Token = string.Empty, 
            TwoFactorEnabled = user.TwoFactorEnabled,
            IsVideoCallEnabled = user.Member?.IsVideoCallEnabled ?? false,
            Roles = roles.ToList()
        };
    }
}
