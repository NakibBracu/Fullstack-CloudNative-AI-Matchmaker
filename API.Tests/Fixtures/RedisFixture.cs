using StackExchange.Redis;
using Testcontainers.Redis;

namespace API.Tests.Fixtures;

/// <summary>
/// Starts a throwaway Redis container once for all tests in the "Redis" collection.
/// It runs on a random port, so it never touches the developer's own Redis data.
/// Requires Docker to be running.
/// </summary>
public sealed class RedisFixture : IAsyncLifetime
{
    // Same image tag as docker-compose.yml, so tests run against what production runs.
    private readonly RedisContainer _container = new RedisBuilder("redis:8-alpine").Build();

    public IConnectionMultiplexer Connection { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        await _container.StartAsync();
        Connection = await ConnectionMultiplexer.ConnectAsync(_container.GetConnectionString());
    }

    public async Task DisposeAsync()
    {
        if (Connection != null) await Connection.DisposeAsync();
        await _container.DisposeAsync();
    }
}

[CollectionDefinition("Redis")]
public sealed class RedisCollection : ICollectionFixture<RedisFixture>;
