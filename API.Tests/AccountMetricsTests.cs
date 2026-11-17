using System.Diagnostics.Metrics;
using API.Data;
using API.DTOs;
using API.Entities;
using API.Helpers;
using API.Metrics;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using System.ComponentModel.DataAnnotations;

namespace API.Tests;

public class GendersTests
{
    [Theory]
    [InlineData("male", "male")]
    [InlineData("Male", "male")]
    [InlineData(" FEMALE ", "female")]
    [InlineData("other", "unknown")]
    [InlineData("", "unknown")]
    [InlineData(null, "unknown")]
    public void Normalize_maps_to_a_fixed_set(string? input, string expected)
    {
        Assert.Equal(expected, Genders.Normalize(input));
    }

    [Theory]
    [InlineData("male", true)]
    [InlineData("female", true)]
    [InlineData("Male", false)]
    [InlineData("other", false)]
    [InlineData("aaa1", false)]
    public void RegisterDto_only_accepts_male_or_female(string gender, bool valid)
    {
        var dto = new RegisterDto
        {
            DisplayName = "x", Email = "x@example.com", Password = "Pa$$w0rd",
            Gender = gender, City = "c", Country = "c", DateOfBirth = new DateOnly(2000, 1, 1)
        };

        var ok = Validator.TryValidateObject(dto, new ValidationContext(dto), [], validateAllProperties: true);

        Assert.Equal(valid, ok);
    }
}

public sealed class AccountMetricsTests : IDisposable
{
    private sealed class ManualClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 11, 17, 12, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private readonly SqliteConnection connection = new("DataSource=:memory:");
    private readonly ServiceProvider services;
    private readonly ManualClock clock = new();
    private readonly AccountMetrics metrics;
    private readonly MeterListener listener = new();
    private readonly List<(string Instrument, long Value, Dictionary<string, object?> Tags)> recorded = [];

    public AccountMetricsTests()
    {
        connection.Open();

        services = new ServiceCollection()
            .AddMetrics()
            .AddDbContext<AppDbContext>(o => o.UseSqlite(connection))
            .BuildServiceProvider();

        using (var scope = services.CreateScope())
            scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.EnsureCreated();

        var meterFactory = services.GetRequiredService<IMeterFactory>();
        metrics = new AccountMetrics(
            meterFactory,
            services.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<AccountMetrics>.Instance,
            clock);

        // Only listen to the meter created by this test's factory, so parallel tests can't interfere.
        listener.InstrumentPublished = (instrument, l) =>
        {
            if (ReferenceEquals(instrument.Meter.Scope, meterFactory))
                l.EnableMeasurementEvents(instrument);
        };
        listener.SetMeasurementEventCallback<long>((instrument, value, tags, _) =>
        {
            var dict = new Dictionary<string, object?>();
            foreach (var t in tags) dict[t.Key] = t.Value;
            recorded.Add((instrument.Name, value, dict));
        });
        listener.Start();
    }

    public void Dispose()
    {
        listener.Dispose();
        services.Dispose();
        connection.Dispose();
    }

    private void AddMember(string gender, DateTime created)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var id = Guid.NewGuid().ToString();
        db.Users.Add(new AppUser
        {
            Id = id,
            DisplayName = "m",
            UserName = id,
            Member = new Member
            {
                Id = id, DisplayName = "m", Gender = gender, City = "c", Country = "c",
                Created = created, LastActive = created
            }
        });
        db.SaveChanges();
    }

    private List<(string Instrument, long Value, Dictionary<string, object?> Tags)> Collect()
    {
        recorded.Clear();
        listener.RecordObservableInstruments();
        return [.. recorded];
    }

    private Dictionary<string, long> CurrentByGender() =>
        Collect().Where(r => r.Instrument == "members_current")
                 .ToDictionary(r => (string)r.Tags["gender"]!, r => r.Value);

    [Fact]
    public void Counter_label_is_normalized()
    {
        metrics.MemberRegistered("Female ");
        metrics.MemberRegistered("aaa1");

        Assert.Equal(["female", "unknown"],
            recorded.Where(r => r.Instrument == "members_registered").Select(r => (string)r.Tags["gender"]!));
    }

    [Fact]
    public void Current_members_merges_case_variants()
    {
        AddMember("male", new DateTime(2026, 1, 5));
        AddMember("Male", new DateTime(2026, 1, 6));
        AddMember("female", new DateTime(2026, 2, 1));

        var current = CurrentByGender();

        Assert.Equal(2, current["male"]);
        Assert.Equal(1, current["female"]);
        Assert.Equal(2, current.Count);
    }

    [Fact]
    public void By_month_skips_unset_created_dates()
    {
        AddMember("male", new DateTime(2026, 3, 10));
        AddMember("male", DateTime.MinValue);

        var byMonth = Collect().Where(r => r.Instrument == "members_registered_by_month").ToList();

        var only = Assert.Single(byMonth);
        Assert.Equal("2026-03", only.Tags["month"]);
        Assert.Equal(1, only.Value);
    }

    [Fact]
    public void Gauge_values_are_cached_until_the_cache_expires()
    {
        AddMember("female", new DateTime(2026, 1, 1));
        Assert.Equal(1, CurrentByGender()["female"]);

        AddMember("female", new DateTime(2026, 1, 2));
        clock.Now += AccountMetrics.GaugeCacheDuration - TimeSpan.FromSeconds(1);
        Assert.Equal(1, CurrentByGender()["female"]); // still cached

        clock.Now += TimeSpan.FromSeconds(2);
        Assert.Equal(2, CurrentByGender()["female"]); // refreshed
    }

    [Fact]
    public void Database_failure_keeps_last_known_values()
    {
        AddMember("male", new DateTime(2026, 1, 1));
        Assert.Equal(1, CurrentByGender()["male"]);

        connection.Close(); // in-memory DB is gone; queries now fail
        clock.Now += AccountMetrics.GaugeCacheDuration;

        Assert.Equal(1, CurrentByGender()["male"]);
    }

    [Fact]
    public void Database_failure_with_no_cache_reports_nothing_instead_of_throwing()
    {
        connection.Close();

        Assert.Empty(CurrentByGender());
    }
}
