using API.Interfaces;
using Hangfire;

namespace API.Jobs
{
    /// <summary>
    /// Adds a newly registered user's email to the Redis Bloom filter.
    /// Enqueued by both sign-up paths (email/password and Google).
    /// If Redis is down, AddAsync throws and Hangfire retries with back-off;
    /// the job is stored in SQLite, so it survives API restarts.
    /// </summary>
    public class BloomFilterJob(IUserBloomService bloomService, ILogger<BloomFilterJob> logger)
    {
        [AutomaticRetry(Attempts = 10)]
        public async Task AddEmailAsync(string email)
        {
            await bloomService.AddAsync(email);
            logger.LogInformation("Added {Email} to the Bloom filter.", email);
        }
    }
}
