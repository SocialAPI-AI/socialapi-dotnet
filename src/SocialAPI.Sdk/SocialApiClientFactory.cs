using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Kiota.Abstractions;
using Microsoft.Kiota.Abstractions.Authentication;
using Microsoft.Kiota.Abstractions.Serialization;
using Microsoft.Kiota.Http.HttpClientLibrary;
using Microsoft.Kiota.Http.HttpClientLibrary.Middleware.Options;
using Microsoft.Kiota.Serialization.Json;

namespace SocialApi;

/// <summary>Creates a <see cref="SocialApiClient"/> from an API key.</summary>
public static class SocialApiClientFactory
{
    /// <summary>The base URL of the production API.</summary>
    public const string DefaultBaseUrl = "https://api.social-api.ai/v1";

    /// <summary>How long a call may take, retries included, when no timeout is given: 100 seconds.</summary>
    public static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(100);

    private const int MaxRetries = 2;
    private static readonly TimeSpan MaxRetryWait = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Creates a client. Create one and reuse it for the life of your application.
    /// A GET answered 429, 503 or 504 is sent again at most twice. Other methods are never retried.
    /// </summary>
    /// <param name="apiKey">Your API key. It is sent only to the host of <paramref name="baseUrl"/>.</param>
    /// <param name="baseUrl">The base URL of the API, <see cref="DefaultBaseUrl"/> by default. It must use https, except on a loopback address.</param>
    /// <param name="timeout">How long a call may take, retries included. <see cref="DefaultTimeout"/> by default.</param>
    /// <returns>The client.</returns>
    /// <exception cref="ArgumentException">The API key is empty, or the base URL is not an absolute https URL.</exception>
    public static SocialApiClient Create(string apiKey, string? baseUrl = null, TimeSpan? timeout = null)
    {
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            throw new ArgumentException("The API key is empty.", nameof(apiKey));
        }
        baseUrl = (baseUrl ?? DefaultBaseUrl).TrimEnd('/');
        if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out var uri)
            || !(uri.Scheme == Uri.UriSchemeHttps || (uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback)))
        {
            throw new ArgumentException("The base URL must be an absolute https URL.", nameof(baseUrl));
        }

        var http = KiotaClientFactory.Create(optionsForHandlers: new IRequestOption[]
        {
            new RetryHandlerOption { ShouldRetry = ShouldRetry, RetriesTimeLimit = MaxRetryWait },
        });
        http.Timeout = timeout ?? DefaultTimeout;
        // JSON only: Kiota's default registry, shared by the process, also has a text parser,
        // which turns a text/plain error into an InvalidOperationException without the status.
        var parsers = new ParseNodeFactoryRegistry { ContentTypeAssociatedFactories = { ["application/json"] = new JsonParseNodeFactory() } };
        return new SocialApiClient(new HttpClientRequestAdapter(new ApiKeyProvider(apiKey, uri), parsers, httpClient: http) { BaseUrl = baseUrl });
    }

    // Kiota's default also repeats a write, which could publish a post or a reply twice.
    // Stopping here, below Kiota's own limit of 3, returns the last response instead of an AggregateException.
    private static bool ShouldRetry(int delay, int attempt, HttpResponseMessage response) =>
        attempt < MaxRetries
        && response.RequestMessage?.Method == HttpMethod.Get
        && (int)response.StatusCode is (429 or 503 or 504);

    // Kiota's own ApiKeyAuthenticationProvider refuses http, even for a local test server.
    private sealed class ApiKeyProvider(string apiKey, Uri baseUrl) : IAuthenticationProvider
    {
        public Task AuthenticateRequestAsync(RequestInformation request, Dictionary<string, object>? additionalAuthenticationContext = null, CancellationToken cancellationToken = default)
        {
            if (Uri.Compare(request.URI, baseUrl, UriComponents.SchemeAndServer, UriFormat.UriEscaped, StringComparison.OrdinalIgnoreCase) == 0)
            {
                request.Headers.Add("Authorization", "Bearer " + apiKey);
            }
            return Task.CompletedTask;
        }
    }
}
