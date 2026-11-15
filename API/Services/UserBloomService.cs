using API.Interfaces;
using StackExchange.Redis;

namespace API.Services
{
    public class UserBloomService : IUserBloomService
    {
        private readonly IConnectionMultiplexer _redis;
        private readonly ILogger<UserBloomService> _logger;
        private readonly string _filterName;
        private readonly double _errorRate;
        private readonly int _expectedItems;
        private readonly RedisKey[] _checkKeys;

        // BF.EXISTS on a missing key returns 0 ("definitely not registered"). That would be a WRONG answer
        // for real users while the filter is empty or half-seeded (e.g. Redis was down at start-up, or
        // Redis lost its data). So the filter is only trusted once the "ready" marker exists, and the
        // marker is written only after a complete seed. Both checks run in one round trip.
        private const string CheckScript = @"
if redis.call('EXISTS', KEYS[1], KEYS[2]) < 2 then return -1 end
return redis.call('BF.EXISTS', KEYS[1], ARGV[1])";

        public UserBloomService(
            IConnectionMultiplexer redis,
            IConfiguration config,
            ILogger<UserBloomService> logger)
        {
            _redis = redis ?? throw new ArgumentNullException(nameof(redis));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));

            var section = config.GetSection("Redis:BloomFilter");
            _filterName = section.GetValue<string>("Key") ?? "app:bloom:users";
            _errorRate = section.GetValue<double>("ErrorRate", 0.01);
            _expectedItems = section.GetValue<int>("ExpectedCapacity", 2000000);
            _checkKeys = new RedisKey[] { _filterName, _filterName + ":ready" };
        }

        /// <summary>Creates the filter. Throws on any error except "already exists".</summary>
        private async Task ReserveAsync(IDatabase db)
        {
            try
            {
                // BF.RESERVE creates a scalable filter by default: once it reaches capacity,
                // Redis adds another layer automatically, so no separate "scalable" command is needed.
                await db.ExecuteAsync("BF.RESERVE", _filterName,
                    _errorRate.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    _expectedItems);
                _logger.LogInformation("Bloom filter created: {Filter}", _filterName);
            }
            catch (RedisServerException ex) when (ex.Message.Contains("item exists"))
            {
                // The filter was saved from a previous run. This is a success state.
            }
        }

        public async Task SeedAsync(IReadOnlyCollection<string> emails)
        {
            var db = _redis.GetDatabase();
            await ReserveAsync(db);

            var normalized = emails
                .Where(e => !string.IsNullOrWhiteSpace(e))
                .Select(e => e.ToLowerInvariant())
                .Distinct();

            // BF.MADD adds up to 500 emails in a single round trip.
            foreach (var chunk in normalized.Chunk(500))
            {
                var args = new object[chunk.Length + 1];
                args[0] = _filterName;
                Array.Copy(chunk, 0, args, 1, chunk.Length);
                await db.ExecuteAsync("BF.MADD", args);
            }

            // Only now is the filter complete enough to say "definitely not".
            await db.StringSetAsync(_checkKeys[1], DateTime.UtcNow.ToString("O"));
        }

        public async Task EnsureFilterExistsAsync()
        {
            try
            {
                await ReserveAsync(_redis.GetDatabase());
            }
            catch (RedisServerException ex) when (ex.Message.Contains("unknown command"))
            {
                // The Redis server has no Bloom commands (e.g. redis:7-alpine). The app still works:
                // MightContainAsync fails open, so every email check goes to SQL.
                _logger.LogError(
                    "Redis has no Bloom filter commands (BF.*). Use Redis 8+ (redis:8-alpine). " +
                    "Email checks will fall back to the database until this is fixed.");
            }
            catch (RedisConnectionException ex)
            {
                _logger.LogWarning(ex, "Redis is offline during startup. Bloom filter initialization skipped.");
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "BF.RESERVE failed. Filter will be created implicitly on first add.");
            }
        }

        public async Task AddAsync(string email)
        {
            if (string.IsNullOrWhiteSpace(email)) return;

            // Deliberately NOT catching errors: this runs inside BloomFilterJob, and an exception
            // makes Hangfire retry later (e.g. after Redis comes back). Swallowing it would leave
            // the user out of the filter, and the filter would then wrongly say "not registered".
            // BF.INSERT (unlike BF.ADD) creates a missing filter with OUR size, not Redis's tiny default.
            var db = _redis.GetDatabase();
            await db.ExecuteAsync("BF.INSERT", _filterName,
                "CAPACITY", _expectedItems,
                "ERROR", _errorRate.ToString(System.Globalization.CultureInfo.InvariantCulture),
                "ITEMS", email.ToLowerInvariant());
        }

        public async Task<bool> MightContainAsync(string email)
        {
            if (string.IsNullOrWhiteSpace(email)) return false;

            try
            {
                var db = _redis.GetDatabase();
                var result = (long)await db.ScriptEvaluateAsync(CheckScript, _checkKeys,
                    new RedisValue[] { email.ToLowerInvariant() });

                if (result == -1)
                {
                    // Filter not fully seeded yet (or Redis lost its data). Fail open: let SQL decide.
                    _logger.LogDebug("Bloom filter not ready. Bypassing it for {Email}.", email);
                    return true;
                }

                return result == 1;
            }
            catch (RedisConnectionException ex)
            {
                // CRITICAL FAIL-OPEN LOGIC: 
                // Redis is down. Return TRUE to force the app to check the SQL database.
                _logger.LogWarning(ex, "Redis offline. Bypassing Bloom filter for {Email}.", email);
                return true;
            }
            catch (Exception ex)
            {
                // Catch-all fail-open
                _logger.LogError(ex, "Unexpected error checking Bloom filter. Failing open.");
                return true;
            }
        }
    }
}
