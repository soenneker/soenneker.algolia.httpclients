using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Soenneker.Utils.HttpClientCache;

namespace Soenneker.Algolia.HttpClients.Tests;

public sealed class ClientConfigurationTests
{
    [Test]
    public async Task CachedClientAndNewProviderUseIndependentSettings(CancellationToken cancellationToken)
    {
        using var cache = new HttpClientCache();
        IConfiguration config = new ConfigurationBuilder().AddInMemoryCollection().Build();
        config["Algolia:ApiKey"] = "sample";
        config["Algolia:ApplicationId"] = "app-id";
        config["Algolia:ClientBaseUrl"] = "https://initial.invalid/";

        await using var first = new AlgoliaOpenApiHttpClient(cache, config);
        var original = await first.Get(cancellationToken);
        if (original.BaseAddress != new Uri("https://initial.invalid/"))
            throw new InvalidOperationException("Unexpected initial endpoint.");
        if (original.DefaultRequestHeaders.GetValues("X-Algolia-API-Key").Single() != "sample")
            throw new InvalidOperationException("Unexpected default header.");

        config["Algolia:ClientBaseUrl"] = "https://override.invalid/api/";
        config["Algolia:AuthHeaderName"] = "X-Example";
        config["Algolia:AuthHeaderValueTemplate"] = "key-{token}-{token}";
        if (!ReferenceEquals(original, await first.Get(cancellationToken)))
            throw new InvalidOperationException("The cached client changed.");

        await using var second = new AlgoliaOpenApiHttpClient(cache, config);
        var client = await second.Get(cancellationToken);
        if (ReferenceEquals(original, client) || client.BaseAddress != new Uri("https://override.invalid/api/"))
            throw new InvalidOperationException("New provider did not use the configured endpoint.");
        if (client.DefaultRequestHeaders.GetValues("X-Example").Single() != "key-sample-sample")
            throw new InvalidOperationException("Custom token substitution failed.");
        if (client.DefaultRequestHeaders.GetValues("X-Algolia-Application-Id").Single() != "app-id")
            throw new InvalidOperationException("Missing application identifier.");
    }
}
