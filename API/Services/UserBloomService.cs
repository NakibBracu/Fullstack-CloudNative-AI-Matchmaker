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
        }

        public async Task EnsureFilterExistsAsync()
        {
            try
            {
                var db = _redis.GetDatabase();

                // Try scalable reserve first
                await db.ExecuteAsync("BF.SCRESERVE", _filterName,
                    _errorRate.ToString(System.Globalization.CultureInfo.InvariantCulture));

                _logger.LogInformation("Scalable Bloom Filter initialized: {Filter}", _filterName);
            }
            catch (RedisServerException ex) when (ex.Message.Contains("unknown command"))
            {
                // Fallback to standard reserve if scalable isn't supported by your Redis version
                _logger.LogWarning("BF.SCRESERVE unknown. Falling back to BF.RESERVE.");
                try
                {
                    var db = _redis.GetDatabase();
                    await db.ExecuteAsync("BF.RESERVE", _filterName,
                        _errorRate.ToString(System.Globalization.CultureInfo.InvariantCulture),
                        _expectedItems);
                }
                catch (RedisServerException fallbackEx) when (fallbackEx.Message.Contains("item exists"))
                {
                    _logger.LogInformation("Standard Bloom Filter already exists: {Filter}. Ready for use.", _filterName);
                }
                catch (Exception fallbackEx)
                {
                    _logger.LogWarning(fallbackEx, "BF.RESERVE failed. Filter will be implicitly created on first Add.");
                }
            }
            catch (RedisServerException ex) when (ex.Message.Contains("item exists")) // <--- ADD THIS BLOCK
            {
                // The filter was saved from a previous run. This is a success state.
                _logger.LogInformation("Scalable Bloom Filter already exists: {Filter}. Ready for use.", _filterName);
            }
            catch (RedisConnectionException ex)
            {
                _logger.LogWarning(ex, "Redis is offline during startup. Bloom filter initialization skipped.");
            }
        }

        public async Task AddAsync(string email)
        {
            if (string.IsNullOrWhiteSpace(email)) return;

            try
            {
                var db = _redis.GetDatabase();
                await db.ExecuteAsync("BF.ADD", _filterName, email.ToLowerInvariant());
            }
            catch (RedisConnectionException ex)
            {
                // Fail silently. Do not interrupt the user's registration.
                _logger.LogWarning(ex, "Redis offline. Could not add {Email} to Bloom filter.", email);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error adding to Bloom filter.");
            }
        }

        public async Task<bool> MightContainAsync(string email)
        {
            if (string.IsNullOrWhiteSpace(email)) return false;

            try
            {
                var db = _redis.GetDatabase();
                var result = await db.ExecuteAsync("BF.EXISTS", _filterName, email.ToLowerInvariant());

                return result.Type == ResultType.Integer && (long)result == 1;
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
