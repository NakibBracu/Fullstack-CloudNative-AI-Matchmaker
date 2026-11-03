using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;

namespace API.Entities
{
    [Index(nameof(IdempotencyKey), IsUnique = true)]
    public class IdempotentRequest
    {
        // The actual Primary Key (keeps SQL Server fast and orderly)
        public long Id { get; set; }

        // The Unique Key (Max length prevents EF Core from creating a MAX text column, which cannot be indexed)
        [MaxLength(100)]
        public string IdempotencyKey { get; set; } = null!;

        [MaxLength(255)]
        public string Path { get; set; } = null!;

        public int StatusCode { get; set; }

        public string? ResponseBody { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
