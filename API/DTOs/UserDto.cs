namespace API.DTOs;

public class UserDto
{
    public required string Id { get; set; }
    public required string DisplayName { get; set; }

    public required string Email { get; set; }
    public string? ImageUrl { get; set; }
    public required string Token { get; set; }

    public bool TwoFactorEnabled { get; set; }

    public bool IsVideoCallEnabled { get; set; }
    // ADD THIS PROPERTY:
    public List<string> Roles { get; set; } = new();
}
