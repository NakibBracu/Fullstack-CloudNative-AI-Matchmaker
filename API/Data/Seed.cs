using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using API.DTOs;
using API.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace API.Data;

public class Seed
{
    public static async Task SeedUsers(UserManager<AppUser> userManager)
    {
        if (await userManager.Users.AnyAsync())
        {
            return;
        } 

        var memberData = await File.ReadAllTextAsync("Data/UserSeedData.json");
        var members = JsonSerializer.Deserialize<List<SeedUserDto>>(memberData);

        if (members is null)
        {
            Console.WriteLine("No members in Seed Data!");
            return;
        }

        
        foreach (var member in members)
        {
            
            var user = new AppUser
            {
                Id = member.Id,
                Email = member.Email,
                UserName = member.Email,
                DisplayName = member.DisplayName,
                ImageUrl = member.ImageUrl,
                EmailConfirmed = true, // Add this for seeded members too
                Member = new Member
                {
                    Id = member.Id,
                    DisplayName = member.DisplayName,
                    Description = member.Description,
                    DateOfBirth = member.DateOfBirth,
                    ImageUrl = member.ImageUrl,
                    Gender = member.Gender,
                    City = member.City,
                    Country = member.Country,
                    LastActive = member.LastActive,
                    Created = member.Created
                }

            };

            user.Member.Photos.Add(new Photo
            {
                Url = member.ImageUrl!,
                MemberId = member.Id,
                IsApproved = true
            });

            var result = await userManager.CreateAsync(user, "Pa$$w0rd");

            if (!result.Succeeded)
            {
                Console.WriteLine($"Failed to create user {user.Email}: {string.Join(", ", result.Errors.First().Description)}");
            }

            await userManager.AddToRoleAsync(user, "Member");
        }

        var admin = new AppUser
        {
          Id = "admin-id",
          UserName = "admin@test.com",
          Email = "admin@test.com",
          DisplayName = "Admin",
          EmailConfirmed = true, // Explicitly set to true here
            Member = new Member
            {
                Id = "admin-id",
                DisplayName = "Admin",
                Gender = "male", // Provide a default or valid gender for your system
                City = "Admin City",
                Country = "Admin Country",
                DateOfBirth = new DateOnly(1990, 1, 1),
                Created = DateTime.UtcNow,
                LastActive = DateTime.UtcNow,
                Description = "System Administrator"
            }
        };
       
       await userManager.CreateAsync(admin, "Pa$$w0rd");
       await userManager.AddToRolesAsync(admin,["Admin","Moderator"]);
        
    }
}
