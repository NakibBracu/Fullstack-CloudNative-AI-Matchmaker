using Microsoft.AspNetCore.Identity;

namespace API.Entities
{
    public class UserLoginHistory
    {
        public long Id { get; set; }

        // Foreign Key pointing to AppUser
        public string UserId { get; set; } = string.Empty;
        public virtual AppUser User { get; set; } = null!;

        public string IpAddress { get; set; } = string.Empty;
        public string UserAgent { get; set; } = string.Empty;

        public DateTime LoggedInAtUtc { get; set; } = DateTime.UtcNow;
        public bool WasMfaChallenged { get; set; }
    }
}
