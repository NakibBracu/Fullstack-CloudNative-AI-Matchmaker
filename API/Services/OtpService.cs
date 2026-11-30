using API.Entities;
using API.Enums;
using API.Interfaces;
using Microsoft.EntityFrameworkCore;
using StackExchange.Redis;
using Polly.CircuitBreaker;
using System.Security.Cryptography;
using System.Text;

namespace API.Services
{
    public class OtpService : IOtpService
    {
        private readonly IDatabase _redisDb;
        private readonly string _hmacSecret;
        private readonly ILogger<OtpService> _logger;
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly AsyncCircuitBreakerPolicy _circuitBreaker;

        public OtpService(
            IConnectionMultiplexer redis,
            IConfiguration config,
            ILogger<OtpService> logger,
            IServiceScopeFactory scopeFactory,
            AsyncCircuitBreakerPolicy circuitBreaker)
        {
            _redisDb = redis.GetDatabase();
            _hmacSecret = config["OtpSettings:HmacSecret"]
                          ?? throw new ArgumentNullException("HMAC Secret is missing");
            _logger = logger;
            _scopeFactory = scopeFactory;
            _circuitBreaker = circuitBreaker;
        }

        public async Task<(string ChallengeId, string PlainOtp)> GenerateOtpAsync(string email, OtpPurpose purpose, string? binding = null)
        {
            var plainOtp = RandomNumberGenerator.GetInt32(100000, 999999).ToString();
            var challengeId = Guid.NewGuid().ToString();
            var hashedOtp = HashOtp(plainOtp, binding);

            var redisKey = $"otp:{challengeId}";
            var hashFields = new HashEntry[]
            {
                new HashEntry("hash", hashedOtp),
                new HashEntry("attempts_left", 3),
                new HashEntry("email", email),
                new HashEntry("purpose", purpose.ToString())
            };

            try
            {
                await _circuitBreaker.ExecuteAsync(async () =>
                {
                    await _redisDb.HashSetAsync(redisKey, hashFields);
                    await _redisDb.KeyExpireAsync(redisKey, TimeSpan.FromMinutes(10));
                });

                return (challengeId, plainOtp);
            }
            catch (Exception ex) when (IsRedisFailure(ex))
            {
                LogRedisFallback(ex, "generating OTP", email);

                using var scope = _scopeFactory.CreateScope();
                var dbContext = scope.ServiceProvider.GetRequiredService<Data.AppDbContext>();

                var record = new OtpRecord
                {
                    ChallengeId = challengeId,
                    Email = email,
                    Hash = hashedOtp,
                    Purpose = purpose.ToString(),
                    AttemptsLeft = 3,
                    ExpiresAt = DateTime.UtcNow.AddMinutes(10)
                };

                dbContext.OtpRecords.Add(record);
                await dbContext.SaveChangesAsync();

                return (challengeId, plainOtp);
            }
        }

        public async Task<(bool IsValid, string Email, int AttemptsLeft)> VerifyOtpWithAttemptsAsync(string challengeId, string plainOtp, OtpPurpose purpose, string? binding = null)
        {
            var redisKey = $"otp:{challengeId}";
            var submittedHash = HashOtp(plainOtp, binding);

            (int Status, string Email, int AttemptsLeft) redisResult;
            try
            {
                redisResult = await _circuitBreaker.ExecuteAsync(async () =>
                {
                    // One atomic round trip: parallel guesses cannot all see attempts_left = 3.
                    var result = await _redisDb.ScriptEvaluateAsync(
                        VerifyOtpLuaScript,
                        new RedisKey[] { redisKey },
                        new RedisValue[] { submittedHash, purpose.ToString() });

                    var parts = (RedisResult[])result!;
                    return ((int)parts[0], (string?)parts[1] ?? string.Empty, (int)parts[2]);
                });
            }
            catch (Exception ex) when (IsRedisFailure(ex))
            {
                LogRedisFallback(ex, "OTP verification", null);
                return await VerifyInDatabaseAsync(challengeId, submittedHash, purpose);
            }

            // Not in Redis: the code may have been issued while Redis was down and stored
            // in the SQLite fallback table. Check there before reporting "not found".
            if (redisResult.Status == -1)
                return await VerifyInDatabaseAsync(challengeId, submittedHash, purpose);

            return (redisResult.Status == 1, redisResult.Email, redisResult.AttemptsLeft);
        }

        // KEYS[1] = otp:{challengeId}, ARGV[1] = HMAC of the submitted code, ARGV[2] = expected purpose.
        // Returns { status, email, attemptsLeft } where status is 1 = valid, 0 = invalid, -1 = key not found.
        // A purpose mismatch is rejected without spending an attempt.
        private const string VerifyOtpLuaScript = @"
if redis.call('EXISTS', KEYS[1]) == 0 then
  return {-1, '', 0}
end
if redis.call('HGET', KEYS[1], 'purpose') ~= ARGV[2] then
  return {0, '', 0}
end
local attempts = tonumber(redis.call('HGET', KEYS[1], 'attempts_left'))
if not attempts or attempts <= 0 then
  redis.call('DEL', KEYS[1])
  return {0, '', 0}
end
if redis.call('HGET', KEYS[1], 'hash') == ARGV[1] then
  local email = redis.call('HGET', KEYS[1], 'email')
  redis.call('DEL', KEYS[1])
  return {1, email, 0}
end
attempts = redis.call('HINCRBY', KEYS[1], 'attempts_left', -1)
if attempts <= 0 then
  redis.call('DEL', KEYS[1])
end
return {0, '', attempts}";

        // SQLite fallback. Each write is a single conditional statement, so concurrent
        // requests cannot spend the same attempt twice or succeed after attempts run out.
        private async Task<(bool IsValid, string Email, int AttemptsLeft)> VerifyInDatabaseAsync(string challengeId, string submittedHash, OtpPurpose purpose)
        {
            using var scope = _scopeFactory.CreateScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<Data.AppDbContext>();
            var now = DateTime.UtcNow;

            var record = await dbContext.OtpRecords.AsNoTracking()
                .FirstOrDefaultAsync(x => x.ChallengeId == challengeId);

            // Wrong flow: reject without touching the record.
            if (record != null && record.Purpose != purpose.ToString())
                return (false, string.Empty, 0);

            if (record == null || record.ExpiresAt < now || record.AttemptsLeft <= 0)
            {
                if (record != null)
                    await dbContext.OtpRecords.Where(x => x.ChallengeId == challengeId).ExecuteDeleteAsync();
                return (false, string.Empty, 0);
            }

            if (record.Hash == submittedHash)
            {
                // Only succeeds if the challenge still has attempts left at the moment of deletion.
                var consumed = await dbContext.OtpRecords
                    .Where(x => x.ChallengeId == challengeId && x.AttemptsLeft > 0 && x.ExpiresAt >= now)
                    .ExecuteDeleteAsync();

                return consumed == 1 ? (true, record.Email, 0) : (false, string.Empty, 0);
            }

            var decremented = await dbContext.OtpRecords
                .Where(x => x.ChallengeId == challengeId && x.AttemptsLeft > 0)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.AttemptsLeft, x => x.AttemptsLeft - 1));

            if (decremented == 0)
                return (false, string.Empty, 0);

            var remaining = await dbContext.OtpRecords.AsNoTracking()
                .Where(x => x.ChallengeId == challengeId)
                .Select(x => (int?)x.AttemptsLeft)
                .FirstOrDefaultAsync() ?? 0;

            if (remaining <= 0)
                await dbContext.OtpRecords.Where(x => x.ChallengeId == challengeId).ExecuteDeleteAsync();

            return (false, string.Empty, remaining);
        }

        public async Task<bool> IsRateLimitedAsync(string email, OtpPurpose purpose)
        {
            var normalizedEmail = email.ToLower();
            var purposeName = purpose.ToString();
            // Separate counter per flow: password-reset spam cannot block MFA login for the same email.
            var rateLimitKey = $"rate_limit:otp_generate:{purposeName}:{normalizedEmail}";

            try
            {
                return await _circuitBreaker.ExecuteAsync(async () =>
                {
                    var attempts = await _redisDb.StringIncrementAsync(rateLimitKey);

                    if (attempts == 1)
                    {
                        await _redisDb.KeyExpireAsync(rateLimitKey, TimeSpan.FromMinutes(10));
                    }

                    return attempts > 3;
                });
            }
            catch (Exception ex) when (IsRedisFailure(ex))
            {
                LogRedisFallback(ex, "rate limiting", email);

                using var scope = _scopeFactory.CreateScope();
                var dbContext = scope.ServiceProvider.GetRequiredService<Data.AppDbContext>();

                var record = await dbContext.OtpRateLimits
                    .FirstOrDefaultAsync(x => x.Email == normalizedEmail && x.Purpose == purposeName);

                if (record == null || record.ExpiresAt < DateTime.UtcNow)
                {
                    if (record != null) dbContext.OtpRateLimits.Remove(record);

                    record = new OtpRateLimit
                    {
                        Email = normalizedEmail,
                        Purpose = purposeName,
                        Attempts = 1,
                        ExpiresAt = DateTime.UtcNow.AddMinutes(10)
                    };
                    dbContext.OtpRateLimits.Add(record);
                }
                else
                {
                    record.Attempts++;
                    dbContext.OtpRateLimits.Update(record);
                }

                await dbContext.SaveChangesAsync();
                return record.Attempts > 3;
            }
        }

        // RedisTimeoutException derives from System.TimeoutException, not RedisException,
        // so it must be listed explicitly or a slow Redis returns 500 instead of failing over.
        private static bool IsRedisFailure(Exception ex) =>
            ex is RedisException || ex is RedisTimeoutException || ex is BrokenCircuitException;

        // With a binding, the hash covers "code|binding", so the same code with a different
        // binding (e.g. another phone number) does not verify. Without one it is unchanged.
        private string HashOtp(string plainOtp, string? binding = null)
        {
            var input = binding == null ? plainOtp : $"{plainOtp}|{binding}";
            using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(_hmacSecret));
            var hashBytes = hmac.ComputeHash(Encoding.UTF8.GetBytes(input));
            return Convert.ToBase64String(hashBytes);
        }

        private void LogRedisFallback(Exception ex, string action, string? email)
        {
            if (ex is BrokenCircuitException)
            {
                _logger.LogWarning("Redis circuit is OPEN. Instant failover to Database for {Action} {Email}", action, email != null ? $"for {email}" : "");
            }
            else
            {
                _logger.LogWarning(ex, "Redis connection failed. Failing over to Database for {Action} {Email}", action, email != null ? $"for {email}" : "");
            }
        }
    }
}