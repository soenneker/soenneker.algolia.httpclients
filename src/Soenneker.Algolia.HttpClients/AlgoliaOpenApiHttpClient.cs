using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Soenneker.Dtos.HttpClientOptions;
using Soenneker.Extensions.Configuration;
using Soenneker.Algolia.HttpClients.Abstract;
using Soenneker.Utils.HttpClientCache.Abstract;

namespace Soenneker.Algolia.HttpClients;

/// <inheritdoc cref="IAlgoliaOpenApiHttpClient" />
public sealed class AlgoliaOpenApiHttpClient : IAlgoliaOpenApiHttpClient
{
    private string? _httpClientCacheKey;

    private readonly IHttpClientCache _httpClientCache;
    private readonly IConfiguration _config;

    public AlgoliaOpenApiHttpClient(IHttpClientCache httpClientCache, IConfiguration config)
    {
        _httpClientCache = httpClientCache;
        _config = config;
    }

    public ValueTask<HttpClient> Get(CancellationToken cancellationToken = default)
    {
        return _httpClientCache.Get(Volatile.Read(ref _httpClientCacheKey) ?? InitializeCacheKey(), _config, static config =>
        {
            var apiKey = config.GetStringStrict("Algolia:ApiKey");
            var applicationId = config.GetStringStrict("Algolia:ApplicationId");
            var baseUrl = config.GetStringStrict("Algolia:ClientBaseUrl");
            string authHeaderName = config["Algolia:AuthHeaderName"] ?? "X-Algolia-API-Key";
            string? template = config["Algolia:AuthHeaderValueTemplate"];
            string authHeaderValue = template is null ? apiKey : template.Replace("{token}", apiKey, StringComparison.Ordinal);

            return new HttpClientOptions
            {
                BaseAddress = new Uri(baseUrl),
                DefaultRequestHeaders = new Dictionary<string, string>
                {
                    {authHeaderName, authHeaderValue},
                    {"X-Algolia-Application-Id", applicationId},
                }
            };
        }, cancellationToken);
    }

    private string InitializeCacheKey()
    {
        Span<byte> bytes = stackalloc byte[16];
        Guid.NewGuid().TryWriteBytes(bytes);
        string key = System.Buffers.Text.Base64Url.EncodeToString(bytes);
        return Interlocked.CompareExchange(ref _httpClientCacheKey, key, null) ?? key;
    }

    public void Dispose()
    {
        if (Volatile.Read(ref _httpClientCacheKey) is { } key)
            _httpClientCache.RemoveSync(key);
    }

    public ValueTask DisposeAsync()
    {
        return Volatile.Read(ref _httpClientCacheKey) is { } key ? _httpClientCache.Remove(key) : default;
    }
}
