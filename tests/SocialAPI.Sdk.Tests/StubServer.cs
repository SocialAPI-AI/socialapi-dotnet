using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace SocialApi.Tests;

/// <summary>A real HTTP server on a free loopback port that gives every request the same answer.</summary>
public sealed class StubServer : IAsyncDisposable
{
    public sealed record Call(string Method, string Path, string? Authorization, string? ContentType, string Body);

    private readonly WebApplication app;

    public List<Call> Calls { get; } = [];
    public int Port => new Uri(app.Urls.Single()).Port;
    public string BaseUrl => $"http://127.0.0.1:{Port}/v1";

    private StubServer(WebApplication app) => this.app = app;

    public static async Task<StubServer> Start(int status, string body, string contentType = "application/json", params (string Name, string Value)[] headers)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        var server = new StubServer(builder.Build());
        server.app.Urls.Add("http://127.0.0.1:0");
        server.app.Run(async context =>
        {
            var request = context.Request;
            var received = await new StreamReader(request.Body).ReadToEndAsync();
            lock (server.Calls)
            {
                server.Calls.Add(new Call(request.Method, request.Path + request.QueryString, request.Headers.Authorization, request.ContentType, received));
            }
            context.Response.StatusCode = status;
            context.Response.ContentType = contentType;
            foreach (var (name, value) in headers)
            {
                context.Response.Headers[name] = value;
            }
            await context.Response.WriteAsync(body);
        });
        await server.app.StartAsync();
        return server;
    }

    public SocialApiClient Client(TimeSpan? timeout = null) => SocialApiClientFactory.Create("sapi_key_test", BaseUrl, timeout);

    public ValueTask DisposeAsync() => app.DisposeAsync();
}
