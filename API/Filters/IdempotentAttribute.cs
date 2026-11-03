using API.Data;
using API.Entities;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using System.Text.Json;

namespace API.Filters
{
    public class IdempotentAttribute : Attribute, IAsyncActionFilter
    {
        private const string HeaderKey = "Idempotency-Key";

        public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
        {
            if (!context.HttpContext.Request.Headers.TryGetValue(HeaderKey, out var idempotencyKeyValues))
            {
                context.Result = new BadRequestObjectResult("Idempotency-Key header is required.");
                return;
            }

            string idempotencyKey = idempotencyKeyValues.ToString();
            var services = context.HttpContext.RequestServices;
            var cache = services.GetRequiredService<IDistributedCache>();
            var dbContext = services.GetRequiredService<AppDbContext>();
            var logger = services.GetRequiredService<ILogger<IdempotentAttribute>>();

            var cacheKey = $"Idempotency:{idempotencyKey}";
            bool redisIsAvailable = true;

            // LAYER 1: REDIS (The fast path)
            try
            {
                var cachedResponse = await cache.GetStringAsync(cacheKey);
                if (!string.IsNullOrEmpty(cachedResponse))
                {
                    var result = JsonSerializer.Deserialize<object>(cachedResponse);
                    context.Result = new OkObjectResult(result);
                    return;
                }
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Redis is down. Falling back strictly to Database for key {Key}", idempotencyKey);
                redisIsAvailable = false;
            }

            // LAYER 2: DATABASE LOCK (The safety net for concurrency)
            var requestRecord = new IdempotentRequest
            {
                IdempotencyKey = idempotencyKey,
                Path = context.HttpContext.Request.Path,
                StatusCode = 202, // 202 = Processing
                CreatedAt = DateTime.UtcNow
            };

            try
            {
                dbContext.IdempotentRequests.Add(requestRecord);
                await dbContext.SaveChangesAsync(); // Commits the lock immediately
            }
            catch (DbUpdateException)
            {
                // UNIQUE CONSTRAINT VIOLATION: Another request beat this one by milliseconds.
                // Clear the tracked entity so it doesn't interfere with subsequent DB operations.
                dbContext.ChangeTracker.Clear();

                var existingRecord = await dbContext.IdempotentRequests
                    .AsNoTracking()
                    .FirstOrDefaultAsync(x => x.IdempotencyKey == idempotencyKey);

                if (existingRecord != null && existingRecord.StatusCode == 202)
                {
                    context.Result = new ConflictObjectResult(new { message = "Request is currently processing. Please wait." });
                    return;
                }

                if (existingRecord != null && !string.IsNullOrEmpty(existingRecord.ResponseBody))
                {
                    var result = JsonSerializer.Deserialize<object>(existingRecord.ResponseBody);
                    context.Result = new ObjectResult(result) { StatusCode = existingRecord.StatusCode };
                    return;
                }

                context.Result = new ConflictObjectResult(new { message = "Duplicate request detected." });
                return;
            }

            // LAYER 3: EXECUTE ACTION
            var executedContext = await next();

            // LAYER 4: UPDATE STATE (Complete or Rollback)
            if (executedContext.Exception == null && executedContext.Result is ObjectResult objectResult)
            {
                var serializedResult = JsonSerializer.Serialize(objectResult.Value);

                // 1. CLEAR TRACKER: Wipe out any unsaved entities left by the controller
                dbContext.ChangeTracker.Clear();

                // 2. Re-attach the lock record and update it
                dbContext.IdempotentRequests.Update(requestRecord);
                requestRecord.StatusCode = objectResult.StatusCode ?? 200;
                requestRecord.ResponseBody = serializedResult;
                await dbContext.SaveChangesAsync();

                // Update Redis
                if (redisIsAvailable)
                {
                    try
                    {
                        await cache.SetStringAsync(cacheKey, serializedResult, new DistributedCacheEntryOptions
                        {
                            AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(24)
                        });
                    }
                    catch (Exception ex)
                    {
                        logger.LogError(ex, "Failed to save response to Redis for key {Key}", idempotencyKey);
                    }
                }
            }
            else
            {
                // 1. CLEAR TRACKER: Remove the "poisoned" entities that caused the exception
                // so we can safely interact with the database without crashing again.
                dbContext.ChangeTracker.Clear();

                // 2. Remove the lock so the user can try again
                dbContext.IdempotentRequests.Remove(requestRecord);
                await dbContext.SaveChangesAsync();
            }
        }
    }
}
