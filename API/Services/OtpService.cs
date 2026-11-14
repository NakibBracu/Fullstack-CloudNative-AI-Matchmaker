using API.Entities;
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

        public async Task<(string ChallengeId, string PlainOtp)> GenerateOtpAsync(string email)
        {
            var plainOtp = RandomNumberGenerator.GetInt32(100000, 999999).ToString();
            var challengeId = Guid.NewGuid().ToString();
            var hashedOtp = HashOtp(plainOtp);

            var redisKey = $"otp:{challengeId}";
            var hashFields = new HashEntry[]
            {
                new HashEntry("hash", hashedOtp),
                new HashEntry("attempts_left", 3),
                new HashEntry("email", email)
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
                    AttemptsLeft = 3,
                    ExpiresAt = DateTime.UtcNow.AddMinutes(10)
                };

                dbContext.OtpRecords.Add(record);
                await dbContext.SaveChangesAsync();

                return (challengeId, plainOtp);
            }
        }

        public async Task<(bool IsValid, string Email)> VerifyOtpAsync(string challengeId, string plainOtp)
        {
            var result = await VerifyOtpWithAttemptsAsync(challengeId, plainOtp);
            return (result.IsValid, result.Email);
        }

        public async Task<(bool IsValid, string Email, int AttemptsLeft)> VerifyOtpWithAttemptsAsync(string challengeId, string plainOtp)
        {
            var redisKey = $"otp:{challengeId}";

            try
            {
                return await _circuitBreaker.ExecuteAsync(async () =>
                {
                    if (!await _redisDb.KeyExistsAsync(redisKey)) return (false, string.Empty, 0);

                    var attemptsLeft = (int)await _redisDb.HashGetAsync(redisKey, "attempts_left");
                    if (attemptsLeft <= 0)
                    {
                        await _redisDb.KeyDeleteAsync(redisKey);
                        return (false, string.Empty, 0);
                    }

                    var storedHash = (string)await _redisDb.HashGetAsync(redisKey, "hash");
                    var email = (string)await _redisDb.HashGetAsync(redisKey, "email");

                    if (storedHash == HashOtp(plainOtp))
                    {
                        await _redisDb.KeyDeleteAsync(redisKey);
                        return (true, email, 0);
                    }

                    var remainingAttempts = (int)await _redisDb.HashDecrementAsync(redisKey, "attempts_left", 1);

                    if (remainingAttempts <= 0)
                        await _redisDb.KeyDeleteAsync(redisKey);

                    return (false, string.Empty, remainingAttempts);
                });
            }
            catch (Exception ex) when (IsRedisFailure(ex))
            {
                LogRedisFallback(ex, "OTP verification", null);

                using var scope = _scopeFactory.CreateScope();
                var dbContext = scope.ServiceProvider.GetRequiredService<Data.AppDbContext>();

                var record = await dbContext.OtpRecords.FirstOrDefaultAsync(x => x.ChallengeId == challengeId);

                if (record == null || record.ExpiresAt < DateTime.UtcNow)
                    return (false, string.Empty, 0);

                if (record.AttemptsLeft <= 0)
                {
                    dbContext.OtpRecords.Remove(record);
                    await dbContext.SaveChangesAsync();
                    return (false, string.Empty, 0);
                }

                if (record.Hash == HashOtp(plainOtp))
                {
                    dbContext.OtpRecords.Remove(record);
                    await dbContext.SaveChangesAsync();
                    return (true, record.Email, 0);
                }

                record.AttemptsLeft--;

                if (record.AttemptsLeft <= 0)
                    dbContext.OtpRecords.Remove(record);
                else
                    dbContext.OtpRecords.Update(record);

                await dbContext.SaveChangesAsync();

                return (false, string.Empty, record.AttemptsLeft);
            }
        }

        public async Task<bool> IsRateLimitedAsync(string email)
        {
            var normalizedEmail = email.ToLower();
            var rateLimitKey = $"rate_limit:otp_generate:{normalizedEmail}";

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

                var record = await dbContext.OtpRateLimits.FirstOrDefaultAsync(x => x.Email == normalizedEmail);

                if (record == null || record.ExpiresAt < DateTime.UtcNow)
                {
                    if (record != null) dbContext.OtpRateLimits.Remove(record);

                    record = new OtpRateLimit
                    {
                        Email = normalizedEmail,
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

        private string HashOtp(string plainOtp)
        {
            using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(_hmacSecret));
            var hashBytes = hmac.ComputeHash(Encoding.UTF8.GetBytes(plainOtp));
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