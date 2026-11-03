using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.AspNetCore.Identity;

namespace API.Entities;
public class AppUser : IdentityUser
{
    public required string DisplayName { get; set; }
    public string? ImageUrl { get; set; }
    public string? RefreshToken { get; set; }
    public DateTime? RefreshTokenExpiry { get; set; }

    public DateTime? LastConfirmationEmailSentAt { get; set; }
    public string? PreviousRefreshToken { get; set; }
    public DateTime? PreviousRefreshTokenExpiry { get; set; }

    // Nav property: configured in AppDbContext via the fluent API
    public Member? Member { get; set; }

}