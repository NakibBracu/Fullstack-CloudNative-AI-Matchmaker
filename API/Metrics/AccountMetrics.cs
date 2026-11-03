using System.Diagnostics.Metrics;
using API.Data;

namespace API.Metrics
{
    public class AccountMetrics
    {
        public const string MeterName = "MatchMaking.API.Account";

        private readonly Counter<long> _membersRegistered;
        private readonly IServiceScopeFactory _scopeFactory;

        public AccountMetrics(
            IMeterFactory meterFactory,
            IServiceScopeFactory scopeFactory)
        {
            _scopeFactory = scopeFactory;

            var meter = meterFactory.Create(MeterName);

            // ---------------------------------------------------------
            // 1. NEW REGISTRATIONS
            // ---------------------------------------------------------
            _membersRegistered = meter.CreateCounter<long>(
                name: "members_registered",
                unit: "{member}",
                description: "Number of members successfully registered");

            // ---------------------------------------------------------
            // 2. CURRENT MEMBERS
            // Includes members that existed before OpenTelemetry started
            // ---------------------------------------------------------
            meter.CreateObservableGauge(
                name: "members_current",
                observeValues: GetCurrentMembers,
                unit: "{member}",
                description: "Current number of members");

            // ---------------------------------------------------------
            // 3. HISTORICAL REGISTRATIONS
            // Based on Member.Created from the database
            // ---------------------------------------------------------
            meter.CreateObservableGauge(
                name: "members_registered_by_month",
                observeValues: GetRegistrationsByMonth,
                unit: "{member}",
                description: "Number of members registered by month and gender");
        }

        // =============================================================
        // NEW REGISTRATION
        // =============================================================

        public void MemberRegistered(string gender)
        {
            _membersRegistered.Add(
                1,
                new KeyValuePair<string, object?>(
                    "gender",
                    gender));
        }

        // =============================================================
        // CURRENT MEMBERS
        // =============================================================

        private IEnumerable<Measurement<long>> GetCurrentMembers()
        {
            using var scope = _scopeFactory.CreateScope();

            var context = scope.ServiceProvider
                .GetRequiredService<AppDbContext>();

            var members = context.Members
                .GroupBy(m => m.Gender)
                .Select(g => new
                {
                    Gender = g.Key,
                    Count = g.LongCount()
                })
                .ToList();

            foreach (var member in members)
            {
                yield return new Measurement<long>(
                    member.Count,
                    new KeyValuePair<string, object?>(
                        "gender",
                        member.Gender));
            }
        }

        // =============================================================
        // HISTORICAL REGISTRATIONS BY MONTH
        // =============================================================

        private IEnumerable<Measurement<long>> GetRegistrationsByMonth()
        {
            using var scope = _scopeFactory.CreateScope();

            var context = scope.ServiceProvider
                .GetRequiredService<AppDbContext>();

            var registrations = context.Members
                .GroupBy(m => new
                {
                    Year = m.Created.Year,
                    Month = m.Created.Month,
                    Gender = m.Gender
                })
                .Select(g => new
                {
                    g.Key.Year,
                    g.Key.Month,
                    g.Key.Gender,
                    Count = g.LongCount()
                })
                .OrderBy(x => x.Year)
                .ThenBy(x => x.Month)
                .ToList();

            foreach (var registration in registrations)
            {
                var month =
                    $"{registration.Year:D4}-{registration.Month:D2}";

                yield return new Measurement<long>(
                    registration.Count,
                    new KeyValuePair<string, object?>("gender", registration.Gender),
                    new KeyValuePair<string, object?>("month", month));
            }
        }
    }
}
