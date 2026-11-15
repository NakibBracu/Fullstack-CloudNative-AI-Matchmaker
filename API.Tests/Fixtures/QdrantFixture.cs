using Qdrant.Client;
using Testcontainers.Qdrant;

namespace API.Tests.Fixtures;

/// <summary>
/// Starts a throwaway Qdrant container once for all tests in the "Qdrant" collection.
/// It runs on random ports, so it never touches the developer's own Qdrant data.
/// Requires Docker to be running.
/// </summary>
public sealed class QdrantFixture : IAsyncLifetime
{
    // Same image tag as docker-compose.yml, so tests run against what production runs.
    private readonly QdrantContainer _container = new QdrantBuilder("qdrant/qdrant:latest").Build();

    public QdrantClient Client { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        await _container.StartAsync();
        Client = new QdrantClient(_container.Hostname, _container.GetMappedPublicPort(6334));
    }

    public async Task DisposeAsync()
    {
        Client?.Dispose();
        await _container.DisposeAsync();
    }
}

[CollectionDefinition("Qdrant")]
public sealed class QdrantCollection : ICollectionFixture<QdrantFixture>;
