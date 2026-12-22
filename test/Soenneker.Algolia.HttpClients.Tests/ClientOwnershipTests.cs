using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Soenneker.Utils.HttpClientCache;

namespace Soenneker.Algolia.HttpClients.Tests;

public sealed class ClientOwnershipTests
{
    [Test]
    public async Task ConcurrentFirstCallsShareOneClient(CancellationToken cancellationToken)
    {
        using var cache = new HttpClientCache();
        IConfiguration config = new ConfigurationBuilder().AddInMemoryCollection().Build();
        config["Algolia:ApiKey"] = "test-key";
        config["Algolia:ApplicationId"] = "test-key";
        config["Algolia:ClientBaseUrl"] = "https://example.invalid/";
        await using var provider = new AlgoliaOpenApiHttpClient(cache, config);
        var calls = new Task<System.Net.Http.HttpClient>[16];
        for (int i = 0; i < calls.Length; i++)
            calls[i] = Task.Run(async () => await provider.Get(cancellationToken), cancellationToken);

        var clients = await Task.WhenAll(calls);
        foreach (var client in clients)
        {
            if (!ReferenceEquals(clients[0], client))
                throw new InvalidOperationException("Concurrent callers received different clients.");
        }
    }

    [Test]
    public async Task DisposingOneProviderPreservesAnotherProvidersClient(CancellationToken cancellationToken)
    {
        using var cache = new HttpClientCache();
        IConfiguration config = new ConfigurationBuilder().AddInMemoryCollection().Build();
        config["Algolia:ApiKey"] = "test-key";
        config["Algolia:ApplicationId"] = "test-key";
        config["Algolia:ClientBaseUrl"] = "https://example.invalid/";
        await using var surviving = new AlgoliaOpenApiHttpClient(cache, config);
        var client = await surviving.Get(cancellationToken);
        using (var other = new AlgoliaOpenApiHttpClient(cache, config))
            _ = await other.Get(cancellationToken);

        if (!ReferenceEquals(client, await surviving.Get(cancellationToken)))
            throw new InvalidOperationException("Disposing another provider evicted this client's cache entry.");
        client.CancelPendingRequests();
    }
}
