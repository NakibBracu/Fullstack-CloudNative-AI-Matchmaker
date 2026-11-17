using System.Diagnostics.Metrics;
using API.Data;
using API.Helpers;

namespace API.Metrics
{
    /// <summary>
    /// Custom membership metrics. Registered as a singleton: the meter and its
    /// instruments are created once, and Counter.Add is thread-safe.
    /// </summary>
    public class AccountMetrics
    {
        public const string MeterName = "MatchMaking.API.Account";

        /// <summary>
        /// How long the database-backed gauge values are reused. The OTel SDK collects
        /// about once a minute, so without this every collection ran two GROUP BY queries.
        /// Membership totals don't need to be fresher than a few minutes.
        /// </summary>
        public static readonly TimeSpan GaugeCacheDuration = TimeSpan.FromMinutes(5);

        private readonly Counter<long> _membersRegistered;
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<AccountMetrics> _logger;
        private readonly TimeProvider _time;

        private readonly Lock _snapshotLock = new();
        private MemberSnapshot? _snapshot;
        private DateTimeOffset _snapshotTakenAt;

        private sealed record MemberSnapshot(
            IReadOnlyList<Measurement<long>> Current,
            IReadOnlyList<Measurement<long>> ByMonth)
        {
            public static readonly MemberSnapshot Empty = new([], []);
        }

        public AccountMetrics(
            IMeterFactory meterFactory,
            IServiceScopeFactory scopeFactory,
            ILogger<AccountMetrics> logger,
            TimeProvider time)
        {
            _scopeFactory = scopeFactory;
            _logger = logger;
            _time = time;

            var meter = meterFactory.Create(MeterName);

            // 1. NEW REGISTRATIONS (since this process started; resets on restart)
            _membersRegistered = meter.CreateCounter<long>(
                name: "members_registered",
                unit: "{member}",
                description: "Number of members successfully registered");

            // 2. CURRENT MEMBERS (from the database, so it includes members
            //    that existed before OpenTelemetry started)
            meter.CreateObservableGauge(
                name: "members_current",
                observeValues: () => GetSnapshot().Current,
                unit: "{member}",
                description: "Current number of members");

            // 3. HISTORICAL REGISTRATIONS (from Member.Created)
            meter.CreateObservableGauge(
                name: "members_registered_by_month",
                observeValues: () => GetSnapshot().ByMonth,
                unit: "{member}",
                description: "Number of members registered by month and gender");
        }

        public void MemberRegistered(string? gender)
        {
            // Normalized so the label can only ever be male, female or unknown.
            _membersRegistered.Add(1, new KeyValuePair<string, object?>("gender", Genders.Normalize(gender)));
        }

        // =============================================================
        // CACHED DATABASE SNAPSHOT FOR BOTH GAUGES
        // =============================================================

        private MemberSnapshot GetSnapshot()
        {
            lock (_snapshotLock)
            {
                var now = _time.GetUtcNow();

                if (_snapshot is not null && now - _snapshotTakenAt < GaugeCacheDuration)
                    return _snapshot;

                try
                {
                    _snapshot = LoadSnapshot();
                    _snapshotTakenAt = now;
                }
                catch (Exception ex)
                {
                    // Keep reporting the last known values rather than dropping the series.
                    // _snapshotTakenAt is not moved, so the next collection retries.
                    _logger.LogWarning(ex,
                        "Could not refresh membership gauges; reporting {Fallback}",
                        _snapshot is null ? "no values" : "the last known values");
                }

                return _snapshot ?? MemberSnapshot.Empty;
            }
        }

        private MemberSnapshot LoadSnapshot()
        {
            using var scope = _scopeFactory.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            // Group by the raw value in SQL, then merge variants like "Male"/"male "
            // in memory so legacy rows can't create extra label values.
            var current = context.Members
                .GroupBy(m => m.Gender)
                .Select(g => new { Gender = g.Key, Count = g.LongCount() })
                .ToList()
                .GroupBy(x => Genders.Normalize(x.Gender))
                .OrderBy(g => g.Key)
                .Select(g => new Measurement<long>(
                    g.Sum(x => x.Count),
                    new KeyValuePair<string, object?>("gender", g.Key)))
                .ToList();

            var byMonth = context.Members
                .Where(m => m.Created.Year > 1) // skip unset dates (0001-01-01)
                .GroupBy(m => new { m.Created.Year, m.Created.Month, m.Gender })
                .Select(g => new { g.Key.Year, g.Key.Month, g.Key.Gender, Count = g.LongCount() })
                .ToList()
                .GroupBy(x => new { x.Year, x.Month, Gender = Genders.Normalize(x.Gender) })
                .OrderBy(g => g.Key.Year).ThenBy(g => g.Key.Month).ThenBy(g => g.Key.Gender)
                .Select(g => new Measurement<long>(
                    g.Sum(x => x.Count),
                    new KeyValuePair<string, object?>("gender", g.Key.Gender),
                    new KeyValuePair<string, object?>("month", $"{g.Key.Year:D4}-{g.Key.Month:D2}")))
                .ToList();

            return new MemberSnapshot(current, byMonth);
        }
    }
}
