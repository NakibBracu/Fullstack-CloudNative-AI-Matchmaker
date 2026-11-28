using API.Data;
using API.DTOs;
using API.Entities;
using API.Filters;
using API.Helpers;
using API.Interfaces;
using API.Jobs;
using API.Metrics;
using API.MiddleWare;
using API.Services;
using API.SignalR;
using Hangfire;
using Hangfire.Dashboard;
using Hangfire.Storage.SQLite;
using MassTransit;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using Polly;
using Polly.CircuitBreaker;
using Qdrant.Client;
using QuestPDF.Infrastructure;
using StackExchange.Redis;
using System.Text;
using System.Threading.RateLimiting;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers()
     .AddJsonOptions(options =>
     {
         // Use IgnoreCycles so it returns a standard JSON array []
         options.JsonSerializerOptions.ReferenceHandler = System.Text.Json.Serialization.ReferenceHandler.IgnoreCycles;
     });

// Ensure SQLite folder exists when using a mounted Docker volume path (e.g., /app/data/matchmaking.db)
var defaultConnStr = builder.Configuration.GetConnectionString("DefaultConnection") ?? "Data source=matchmaking.db";
var sqliteBuilder = new SqliteConnectionStringBuilder(defaultConnStr);
if (!string.IsNullOrEmpty(sqliteBuilder.DataSource))
{
    var dbDir = Path.GetDirectoryName(sqliteBuilder.DataSource);
    if (!string.IsNullOrEmpty(dbDir) && !Directory.Exists(dbDir))
    {
        Directory.CreateDirectory(dbDir);
    }
}

builder.Services.AddDbContext<AppDbContext>(opt =>
{
    opt.UseSqlite(defaultConnStr);
});

var hangfireConnStr = builder.Configuration.GetConnectionString("HangfireConnection") ?? "Data Source=Hangfire.db;";
var hangfireSqliteBuilder = new SqliteConnectionStringBuilder(hangfireConnStr);
var hangfireDbPath = !string.IsNullOrEmpty(hangfireSqliteBuilder.DataSource)
    ? hangfireSqliteBuilder.DataSource
    : "Hangfire.db";

var hangfireDir = Path.GetDirectoryName(hangfireDbPath);
if (!string.IsNullOrEmpty(hangfireDir) && !Directory.Exists(hangfireDir))
{
    Directory.CreateDirectory(hangfireDir);
}

builder.Services.AddHangfire(configuration => configuration
    .SetDataCompatibilityLevel(
        CompatibilityLevel.Version_180)
    .UseSimpleAssemblyNameTypeSerializer()
    .UseRecommendedSerializerSettings()
    .UseSQLiteStorage(hangfireDbPath));

builder.Services.AddHangfireServer(options =>
{
    options.WorkerCount = 1;
});

builder.Services.AddMemoryCache();

// 1. Add Redis Connection
var redisConnectionString = builder.Configuration["Redis:ConnectionString"] ?? "localhost:6379";

var redisOptions = ConfigurationOptions.Parse(redisConnectionString, true);
redisOptions.AbortOnConnectFail = false;
redisOptions.ConnectTimeout = 2000;
redisOptions.SyncTimeout = 500;
redisOptions.AsyncTimeout = 500;

// Use Lazy so the connection is deferred until it is actually needed
var multiplexer = new Lazy<IConnectionMultiplexer>(() => ConnectionMultiplexer.Connect(redisOptions));

// Register it for DI so your OtpService and others can use it
builder.Services.AddSingleton<IConnectionMultiplexer>(sp => multiplexer.Value);

if (builder.Environment.IsDevelopment())
{
    // LOCAL DEV: Store keys in a local folder so dotnet watch never fails if Redis is slow
    builder.Services.AddDataProtection()
        .SetApplicationName("MatchMakingApp")
        .PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(builder.Environment.ContentRootPath, "keys")));
}
else
{
    // PRODUCTION (VPS): Store keys in Redis so they survive container restarts
    builder.Services.AddDataProtection()
        .SetApplicationName("MatchMakingApp")
        .PersistKeysToStackExchangeRedis(
            () => multiplexer.Value.GetDatabase(),
            "DataProtection-Keys"
        );
}


// 👇 ADD THIS NEW SECTION 👇
// 1.5 Configure Redis Circuit Breaker (Polly)
var redisCircuitBreaker = Policy
    .Handle<RedisException>() // Connection drops and server errors
    .Or<RedisTimeoutException>() // Slow/hung Redis: derives from TimeoutException, NOT RedisException
    .CircuitBreakerAsync(
        exceptionsAllowedBeforeBreaking: 5, // Trip the breaker after 5 consecutive failures
        durationOfBreak: TimeSpan.FromSeconds(30) // Wait 30 seconds before trying Redis again
    );

// Register it as a Singleton so the OtpService (and any other service) shares the same breaker state
builder.Services.AddSingleton<AsyncCircuitBreakerPolicy>(redisCircuitBreaker);
// 👆 END OF NEW SECTION 👆

// 2. Configure OTP Rate Limiting
builder.Services.AddRateLimiter(options =>
{
    options.AddPolicy("OtpGenerateLimit", context =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: partition => new FixedWindowRateLimiterOptions
            {
                AutoReplenishment = true,
                /*
                 var clientIp = context.Connection.RemoteIpAddress?.ToString();

                    // Whitelist your 2000-employee corporate office IP, so that they can reset passwords without hitting the rate limit.
                    if (clientIp == "203.0.113.50") 
                    {
                        return RateLimitPartition.GetNoLimiter("CorporateOffice");
                    }
                 */
                // INCREASE THIS: Allow multiple users on the same WiFi/Network to reset passwords
                // a single IP address is allowed to hit the "generate OTP" endpoint 50 times
                PermitLimit = 50,
                Window = TimeSpan.FromMinutes(10),
                QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                QueueLimit = 0
            }));

    // ADD THIS NEW POLICY FOR THE BLOOM FILTER CHECK
    options.AddPolicy("EmailCheckPolicy", context =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: partition => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 5,
                Window = TimeSpan.FromMinutes(1),
                QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                QueueLimit = 0
            }));

    // ADD POLICY FOR LOGIN
    // Prevents credential stuffing / brute-force password guessing
    options.AddPolicy("LoginPolicy", context =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: partition => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 150, // High enough so a single troll can't easily ruin it for an office
                Window = TimeSpan.FromMinutes(1), // Every 1 minute per IP
                QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                QueueLimit = 0 // Don't queue excess requests, reject them immediately
            }));

    // ADD POLICY FOR REGISTRATION
    // Prevents mass-bot account creation even if they bypass CAPTCHA
    options.AddPolicy("RegisterPolicy", context =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: partition => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 3, // Allow 3 registration attempts
                Window = TimeSpan.FromMinutes(10), // Every 10 minutes per IP
                QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                QueueLimit = 0
            }));

    // OTP VERIFY: caps how many guesses one IP can fire at the verify endpoints
    // (/api/otp/verify, /api/account/verify-mfa, /api/account/setup-mfa/verify).
    // The per-challenge 3-attempt limit stops sequential guessing; this stops
    // flooding many parallel guesses. 20/min still leaves room for a shared office IP.
    options.AddPolicy("OtpVerifyLimit", context =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: partition => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 20,
                Window = TimeSpan.FromMinutes(1),
                QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                QueueLimit = 0
            }));

    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
});

builder.Services.Configure<RecaptchaSettings>(
    builder.Configuration.GetSection("Recaptcha"));

builder.Services.AddHttpClient<IRecaptchaService, RecaptchaService>();

// 1. Register Qdrant Client as a Singleton (it manages a persistent gRPC connection pool)
builder.Services.AddSingleton(sp =>
{
    var config = sp.GetRequiredService<IConfiguration>();
    var host = config["Qdrant:Host"] ?? "localhost";
    var port = int.Parse(config["Qdrant:Port"] ?? "6334");
    return new QdrantClient(host, port);
});

// 2. Register the AI Match Service 
// (AddHttpClient registers the service AND provides the configured HttpClient it needs)
builder.Services.AddHttpClient<IAiMatchService, AiMatchService>();

builder.Services.AddAuthentication()
    .AddGoogle(options =>
    {
        options.ClientId = builder.Configuration["Authentication:Google:ClientId"]!;
        options.ClientSecret = builder.Configuration["Authentication:Google:ClientSecret"]!;
        // Maps the temporary callback to Identity's external cookie scheme
        options.SignInScheme = IdentityConstants.ExternalScheme;
        //by default , the callback path is /signin-google. You can change it if needed.
    });

builder.Services.AddScoped<ITokenService, TokenService>();
builder.Services.AddScoped<IOtpService, OtpService>();
builder.Services.AddScoped<IRiskAssessmentService, RiskAssessmentService>();
builder.Services.AddScoped<IPhotoService, PhotoService>();
builder.Services.AddScoped<IUnitOfWork, UnitOfWork>();//all repositories are registered in the unit of work class, so we only need to register the unit of work here. This is a good practice because it allows us to manage all our repositories in one place and makes it easier to maintain and test our code. It also allows us to use the unit of work pattern, which is a design pattern that helps us manage our database transactions more effectively.
builder.Services.Configure<CloudinarySettings>(builder.Configuration.GetSection("CloudinarySettings"));
builder.Services.Configure<BrevoSettings>(
    builder.Configuration.GetSection("Brevo"));
builder.Services.AddHttpClient<IEmailSender, BrevoEmailSender>();
builder.Services.AddSignalR();
builder.Services.AddSingleton<PresenceTracker>();
// Video calls: server-side call records, ring timeout, and per-room Jitsi tokens
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<VideoCallTracker>();
builder.Services.AddHostedService<VideoCallTimeoutService>();
builder.Services.Configure<JitsiSettings>(builder.Configuration.GetSection("Jitsi"));
builder.Services.AddSingleton<IJitsiTokenService, JitsiTokenService>();
builder.Services.AddSingleton<AccountMetrics>();//added custom metics to monitor in graphana
// Register your generator
builder.Services.AddScoped<IVoucherGeneratorService, QuestPdfVoucherService>();
builder.Services.AddIdentityCore<AppUser>(opt =>
{
    opt.Password.RequireNonAlphanumeric = false;
    opt.User.RequireUniqueEmail = true;
    // ADD THESE LOCKOUT SETTINGS
    opt.Lockout.AllowedForNewUsers = true;
    opt.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5); // Lock out for 5 mins
    opt.Lockout.MaxFailedAccessAttempts = 5; // Max 5 wrong passwords
})
.AddRoles<IdentityRole>()
.AddEntityFrameworkStores<AppDbContext>()
.AddSignInManager<SignInManager<AppUser>>() //for google sign-in external
.AddDefaultTokenProviders();

builder.Services.AddScoped<LogUserActivity>();

var frontendUrl = builder.Configuration["FrontendUrl"] ?? "https://localhost:4200";

builder.Services.AddCors(options =>
{
    options.AddPolicy("DevelopmentCors", policy =>
    {
        policy
            .WithOrigins(
                frontendUrl,
                "https://localhost:4200",
                "http://localhost:4200",
                "https://localhost:5200",
                "http://localhost:5200",
                "http://localhost:5000") // Add local & Docker ports so Frontend and Hangfire dashboard work seamlessly
            .AllowAnyHeader()
            .AllowAnyMethod()
            .WithExposedHeaders("X-Remaining-AI-Searches", "Pagination") // for AI serach features limit
            .AllowCredentials();
    });
});

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
.AddJwtBearer(options =>
{
    var tokenKey = builder.Configuration["TokenKey"] ?? throw new KeyNotFoundException("TokenKey not found in Program.cs");
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(tokenKey)),
        // Only accept tokens this API issued for logins. The Google external-registration
        // token is signed with the same key but has a different audience, so it is rejected here.
        ValidateIssuer = true,
        ValidIssuer = AuthTokenConstants.Issuer,
        ValidateAudience = true,
        ValidAudience = AuthTokenConstants.AccessAudience,
        // Default is 5 minutes, which let a "7-minute" token live ~12 minutes. 30 s covers clock drift.
        ClockSkew = TimeSpan.FromSeconds(30)
    };

    options.Events = new JwtBearerEvents
    {
        OnMessageReceived = context =>
        {
            var accessToken = context.Request.Cookies["AccessToken"];

            // SECURITY: only SignalR hubs may send the token in the URL (WebSockets can't always use
            // cookies or headers). Everywhere else a URL token is ignored, because URLs leak into logs,
            // browser history and Referer headers.
            if (string.IsNullOrEmpty(accessToken) &&
                context.HttpContext.Request.Path.StartsWithSegments("/hubs"))
            {
                accessToken = context.Request.Query["access_token"];
            }

            if (!string.IsNullOrEmpty(accessToken))
            {
                context.Token = accessToken;
            }

            return Task.CompletedTask;
        }
    };
    // we use web socket here
    // but we may use long polling or server side events but that is too old
    // we got the accesstoken and can use that in presencehub to get user info
})
// ADD THIS LINE for temporary external login state
.AddCookie(IdentityConstants.ExternalScheme); // for google external-login

builder.Services.AddAuthorizationBuilder()
.AddPolicy("RequireAdminRole", policy => policy.RequireRole("Admin"))
.AddPolicy("ModeratePhotoRole", policy => policy.RequireRole("Admin", "Moderator"));


// Bind the configuration section to the SmsSettings class
builder.Services.Configure<SmsSettings>(builder.Configuration.GetSection("SmsSettings"));

// Register the interface, implementation, and its dedicated HttpClient
builder.Services.AddHttpClient<ISmsService, BulkSmsBdService>();

builder.Services.AddSingleton<IUserBloomService, UserBloomService>(); //Bloom Filter

builder.Logging.AddOpenTelemetry(options =>
{
    options.IncludeFormattedMessage = true;
    options.IncludeScopes = true;
    options.ParseStateValues = true;
});

var otlpEndpoint = builder.Configuration["OpenTelemetry:Endpoint"] ?? "http://localhost:4317";

builder.Services.AddOpenTelemetry()
    .ConfigureResource(resource => resource
        .AddService(
            serviceName: "MatchMaking.API",
            serviceVersion: "1.0.0"))

    // Traces
    .WithTracing(tracing => tracing
        .AddAspNetCoreInstrumentation()
        .AddHttpClientInstrumentation()
        .AddOtlpExporter(options =>
        {
            options.Endpoint =
                new Uri(otlpEndpoint);
        }))

// Metrics
.WithMetrics(metrics => metrics
    .AddAspNetCoreInstrumentation()
    .AddHttpClientInstrumentation()
    .AddRuntimeInstrumentation()
    .AddMeter(AccountMetrics.MeterName) //configured custom metrics
    .AddOtlpExporter(options =>
    {
        options.Endpoint =
            new Uri(otlpEndpoint);
    }))

    // Logs
    .WithLogging(logging => logging
        .AddOtlpExporter(options =>
        {
            options.Endpoint =
                new Uri(otlpEndpoint);
        }));

// 1. Register the PaymentService and its interface for dependency injection
builder.Services.AddScoped<IPaymentService, PaymentService>();
// 2. Production-Ready MassTransit & RabbitMQ Configuration
builder.Services.AddMassTransit(x =>
{
    x.AddConsumer<PaymentCallbackConsumer>();

    // Add the EF Core Outbox using SQLite
    x.AddEntityFrameworkOutbox<AppDbContext>(o =>
    {
        o.UseSqlite(); // Ensure this matches your AddDbContext provider
        o.UseBusOutbox();
    });

    x.UsingRabbitMq((context, cfg) =>
    {
        // Dynamically load credentials from configuration
        var host = builder.Configuration["RabbitMq:Host"] ?? "localhost";
        var virtualHost = builder.Configuration["RabbitMq:VirtualHost"] ?? "/";
        var username = builder.Configuration["RabbitMq:Username"] ?? "guest";
        var password = builder.Configuration["RabbitMq:Password"] ?? "guest";

        cfg.Host(host, virtualHost, h =>
        {
            h.Username(username);
            h.Password(password);
        });

        cfg.ReceiveEndpoint("payment-ipn-queue", e =>
        {
            // Crucial for Prod: Retry transient failures (like DB locks) 3 times, 
            // 5 seconds apart before routing the message to the Dead Letter Queue
            e.UseMessageRetry(r => r.Interval(3, TimeSpan.FromSeconds(5)));

            e.ConfigureConsumer<PaymentCallbackConsumer>(context);
        });
    });
});

QuestPDF.Settings.License = LicenseType.Community;

builder.Services.AddDistributedMemoryCache();

// Configure Cookie Policy for Google OAuth Cross-Site Cookies
builder.Services.Configure<CookiePolicyOptions>(options =>
{
    options.MinimumSameSitePolicy = SameSiteMode.Unspecified;
    options.OnAppendCookie = cookieContext =>
    {
        // Ensure cross-site cookies (like Google OAuth) are always secure
        if (cookieContext.CookieOptions.SameSite == SameSiteMode.None)
        {
            cookieContext.CookieOptions.Secure = true;
        }
    };
});

var signalRBuilder = builder.Services.AddSignalR(options =>
{
    // This will print the actual C# exception to your browser console locally instead of "1011"
    if (builder.Environment.IsDevelopment())
    {
        options.EnableDetailedErrors = true;
    }
});

// ONLY use Redis backplane in Production. Local memory is fine for a single dotnet watch instance.
if (!builder.Environment.IsDevelopment())
{
    signalRBuilder.AddStackExchangeRedis(options =>
    {
        options.Configuration = redisOptions;
    });
}

var app = builder.Build();

// Create AccountMetrics now. It's a lazily-built singleton, so otherwise its observable
// gauges (members_current, members_registered_by_month) don't exist, and the Grafana
// panels stay empty, until the first request that hits an account controller.
app.Services.GetRequiredService<AccountMetrics>();

/*
 If your API is hosted behind Nginx, Docker, or 
Cloudflare, context.Connection.RemoteIpAddress
will return the IP of your proxy server, not the 
actual user. If this happens, your rate limiter will 
treat every user in the world as if they are on the same PC, 
and nobody will be able to log in.
To fix this, you must tell ASP.NET Core to 
read the actual user's IP from the X-Forwarded-For header. 
Add this near the top of your middleware pipeline in Program.cs (before app.UseRateLimiter()):
 */
// Put this near the top of app setup
// Put this near the top of app setup
var forwardedHeadersOptions = new ForwardedHeadersOptions
{
    ForwardedHeaders = Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedFor |
                       Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedProto
};
// CLEAR default restrictions so .NET trusts the Nginx Docker container IP
forwardedHeadersOptions.KnownNetworks.Clear();
forwardedHeadersOptions.KnownProxies.Clear();

app.UseForwardedHeaders(forwardedHeadersOptions);

// 2. COOKIE POLICY MUST BE BEFORE AUTHENTICATION
app.UseCookiePolicy();

// ⬇️ ADD THIS SECURITY MIDDLEWARE HERE ⬇️
app.Use(async (context, next) =>
{
    // ONLY apply the forced HTTPS and Domain fix if we are running in Production (VPS)
    // When you run locally in Visual Studio/VS Code, IsDevelopment() is true, so this is skipped.
    if (!app.Environment.IsDevelopment())
    {
        context.Request.Scheme = "https";
    }

    // Prevents the site from being loaded in an iframe (Clickjacking protection)
    context.Response.Headers.Append("X-Frame-Options", "DENY");
    context.Response.Headers.Append("Content-Security-Policy", "frame-ancestors 'none';");

    // Prevents MIME-sniffing
    context.Response.Headers.Append("X-Content-Type-Options", "nosniff");

    await next();
});
// ⬆️ END OF SECURITY MIDDLEWARE ⬆️


// Get the RecurringJobManager
var recurringJobManager = app.Services.GetRequiredService<IRecurringJobManager>();

// Schedule the cleanup to run daily at 2:00 AM
recurringJobManager.AddOrUpdate<IdempotencyCleanupJob>(
    "cleanup-idempotency-keys",
    job => job.CleanupOldKeysAsync(),
    Cron.Daily(2, 0)
);

app.UseMiddleware<ExceptionMiddleware>();
// app.UseDeveloperExceptionPage(); //Detailed error pages for development automatically added for deverlopment environment
app.UseCors("DevelopmentCors");
app.UseRateLimiter(); // <--- Add this exact line right here!
//AllowCredentials allows cookies to be sent with requests from the specified origins. This is necessary for scenarios where the frontend and backend are on different domains or ports, and you want to maintain user sessions or authentication states across those requests.
app.UseAuthentication();
app.UseAuthorization();
app.UseHangfireDashboard("/hangfire", new DashboardOptions
{
    // Apply the custom filter restricting access to Admins
    Authorization = new[] { new HangfireAuthorizationFilter() }
});
app.MapControllers();
app.MapHub<PresenceHub>("hubs/presence"); // Here we are mapping the PresenceHub to the "hubs/presence" endpoint. This means that clients can connect to this hub using the specified URL path. The PresenceHub is responsible for tracking user presence, allowing users to see who is online and offline in real-time through SignalR.
app.MapHub<MessageHub>("hubs/message");// Here we are mapping the MessageHub to the "hubs/message" endpoint. This means that clients can connect to this hub using the specified URL path. The MessageHub is responsible for handling real-time messaging functionality, allowing users to send and receive messages in real-time through SignalR.
using var scope = app.Services.CreateScope();
var services = scope.ServiceProvider;
try
{
    var context = services.GetRequiredService<AppDbContext>();
    var userManager = services.GetRequiredService<UserManager<AppUser>>();
    // These two lines are for bloomfilter
    var bloomService = services.GetRequiredService<IUserBloomService>();
    await bloomService.EnsureFilterExistsAsync();
    // These two lines are for bloomfilter
    await context.Database.MigrateAsync();
    await context.Connections.ExecuteDeleteAsync(); // Clear the Connections table to remove any existing connection data otherwise it will throw an error when the app starts up and tries to add new connections to the database. This is important for ensuring that the application starts with a clean state for managing user connections.
    await Seed.SeedUsers(userManager);
    // --------------------------------------------------
    var logger = services.GetRequiredService<ILogger<Program>>();
    // --- ADD THESE LINES TO SYNC DB TO BLOOM FILTER ---
    var allUsers = await userManager.Users.Select(u => u.NormalizedEmail).ToListAsync();
    // Fire and forget: runs on a background thread so it doesn't block app startup.
    // Until SeedAsync succeeds, the filter is "not ready" and every check falls back to SQL (correct, just slower).
    // Retries cover Redis being unreachable at start-up (e.g. the container is still starting).
    _ = Task.Run(async () =>
    {
        const int maxAttempts = 40; // 40 x 15s = up to 10 minutes
        for (var attempt = 1; attempt <= maxAttempts; attempt++)
        {
            try
            {
                await bloomService.SeedAsync(allUsers!);
                logger.LogInformation("Successfully background-seeded {Count} emails into the Bloom filter.", allUsers.Count);
                return;
            }
            catch (Exception ex)
            {
                logger.LogWarning("Bloom filter seed attempt {Attempt}/{Max} failed: {Error}", attempt, maxAttempts, ex.Message);
                if (attempt < maxAttempts) await Task.Delay(TimeSpan.FromSeconds(15));
            }
        }
        logger.LogError("Bloom filter was never seeded. Email checks will use the database until the API restarts.");
    });


    if (false)
    {
        // One-time migration for existing users
        var users = await userManager.Users
            .Where(u => !u.EmailConfirmed)
            .ToListAsync();

        foreach (var user in users)
        {
            user.EmailConfirmed = true;

            var result = await userManager.UpdateAsync(user);

            if (!result.Succeeded)
            {
                foreach (var error in result.Errors)
                {
                    logger.LogError(
                        "Failed to confirm email for user {UserId}: {Error}",
                        user.Id,
                        error.Description);
                }
            }
        }

        logger.LogInformation(
            "Existing unconfirmed users marked as email confirmed: {Count}",
            users.Count);
    }

    // --- ONE-TIME QDRANT SEEDING ---
    var aiMatchService = services.GetRequiredService<IAiMatchService>();
    var qdrantClient = services.GetRequiredService<QdrantClient>();

    // Check if Qdrant is currently empty or missing the collection to avoid re-seeding every time you restart
    bool shouldSeedQdrant = false;
    try
    {
        var collectionExists = await qdrantClient.CollectionExistsAsync("ai_profiles_v2");
        if (!collectionExists)
        {
            shouldSeedQdrant = true;
        }
        else
        {
            var collectionInfo = await qdrantClient.GetCollectionInfoAsync("ai_profiles_v2");
            shouldSeedQdrant = (collectionInfo.PointsCount == 0);
        }
    }
    catch (Exception ex)
    {
        logger.LogWarning(ex, "Could not verify Qdrant collection at startup. Skipping initial seed check.");
    }

    if (shouldSeedQdrant)
    {
        logger.LogInformation("Qdrant collection is empty or missing. Seeding AI profiles in the background...");

        // Fire and forget to avoid blocking application startup
        _ = Task.Run(async () =>
        {
            // Create a new scope for the background thread
            using var bgScope = app.Services.CreateScope();
            var bgContext = bgScope.ServiceProvider.GetRequiredService<AppDbContext>();
            var bgAiService = bgScope.ServiceProvider.GetRequiredService<IAiMatchService>();
            var bgLogger = bgScope.ServiceProvider.GetRequiredService<ILogger<Program>>();

            // Fetch all members with their photos
            var allMembers = await bgContext.Members
                .Include(m => m.Photos)
                .ToListAsync();

            foreach (var member in allMembers)
            {
                try
                {
                    var dto = new CreateProfileVectorDto
                    {
                        UserId = member.Id,
                        DisplayName = member.DisplayName ?? "Unknown",
                        Description = member.Description ?? "", // Adjust to your actual bio properties
                        City = member.City ?? "Unknown",
                        Country = member.Country ?? "Unknown",
                        Gender = member.Gender ?? "unknown",

                        // Calculate age if you only have DateOfBirth, otherwise use member.Age if it's a property
                        Age = member.DateOfBirth != default ?
                              (DateTime.UtcNow.Year - member.DateOfBirth.Year) : 25,

                        ImageUrl = member.Photos?.FirstOrDefault(p => p.IsApproved)?.Url ?? ""
                    };

                    await bgAiService.UpsertProfileVectorAsync(dto);

                    // Wait 4 seconds between requests to stay under the Gemini free-tier limit of 15 requests per minute
                    await Task.Delay(4000);
                }
                catch (Exception ex)
                {
                    bgLogger.LogError(ex, $"Failed to seed vector for user {member.Id}");
                }
            }

            bgLogger.LogInformation("Successfully finished seeding Qdrant AI profiles!");
        });
    }

    logger.LogInformation("Application has started!");
}
catch (Exception ex)
{
    var logger = services.GetRequiredService<ILogger<Program>>();
    logger.LogError(ex, "An error occured during migration");
}

app.Run();