using System.ComponentModel.DataAnnotations;

namespace API.Entities
{
    public class OtpRecord
    {
        [Key]
        public string ChallengeId { get; set; } = null!;
        public string Email { get; set; } = null!;
        public string Hash { get; set; } = null!;
        public int AttemptsLeft { get; set; }
        public DateTime ExpiresAt { get; set; }
    }
}
