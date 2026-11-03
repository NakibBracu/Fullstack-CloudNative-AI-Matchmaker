using API.Data;
using Microsoft.EntityFrameworkCore;

namespace API.Jobs
{
    public class IdempotencyCleanupJob(AppDbContext dbContext, ILogger<IdempotencyCleanupJob> logger)
    {
        public async Task CleanupOldKeysAsync()
        {
            logger.LogInformation("Starting idempotency cleanup job.");

            // Keep records for 7 days to cover extreme webhook retry scenarios
            var threshold = DateTime.UtcNow.AddDays(-7);

            // ExecuteDeleteAsync() is EF Core's high-performance bulk delete.
            // It translates directly to a DELETE SQL command without loading entities into memory.
            int deletedCount = await dbContext.IdempotentRequests
                .Where(x => x.CreatedAt < threshold)
                .ExecuteDeleteAsync();

            logger.LogInformation("Deleted {Count} expired idempotency keys.", deletedCount);
        }
    }
}
