using Microsoft.Kiota.Abstractions;
using SocialApi.Models;

namespace SocialApi.Tests;

// Release gate for the generated client: base URL, bearer auth, decoding, error
// mapping, retries, and tolerance of values the spec does not list yet.
public class ClientTests
{
    private const string Post = """{"id":"p_1","status":"published"}""";
    private const string NotFound = """{"error":{"code":"post.not_found","message":"Post not found"},"request_id":"req_1"}""";

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task SendsTheKeyToTheConfiguredBaseUrl()
    {
        await using var server = await StubServer.Start(200, Post);

        await server.Client().Posts["p_1"].GetAsync(cancellationToken: Cancel);

        var call = Assert.Single(server.Calls);
        Assert.Equal("GET", call.Method);
        Assert.Equal("/v1/posts/p_1", call.Path);
        Assert.Equal("Bearer sapi_key_test", call.Authorization);
    }

    [Fact]
    public async Task AcceptsABaseUrlWithATrailingSlash()
    {
        await using var server = await StubServer.Start(200, Post);

        await SocialApiClientFactory.Create("sapi_key_test", server.BaseUrl + "/").Posts["p_1"].GetAsync(cancellationToken: Cancel);

        Assert.Equal("/v1/posts/p_1", Assert.Single(server.Calls).Path);
    }

    [Fact]
    public void UsesTheProductionApiByDefault()
    {
        var request = SocialApiClientFactory.Create("sapi_key_test").Posts["p_1"].ToGetRequestInformation();

        Assert.Equal("https://api.social-api.ai/v1/posts/p_1", request.URI.AbsoluteUri);
    }

    [Fact]
    public async Task DoesNotSendTheKeyToAnotherHost()
    {
        await using var server = await StubServer.Start(200, Post);
        var client = SocialApiClientFactory.Create("sapi_key_test"); // configured for api.social-api.ai

        await client.Posts["p_1"].WithUrl(server.BaseUrl + "/posts/p_1").GetAsync(cancellationToken: Cancel);

        Assert.Null(Assert.Single(server.Calls).Authorization);
    }

    [Fact]
    public async Task DoesNotSendTheKeyToAnotherHostOnARedirect()
    {
        await using var other = await StubServer.Start(200, Post);
        await using var server = await StubServer.Start(307, "", headers: ("Location", $"http://localhost:{other.Port}/v1/posts/p_1"));

        await server.Client().Posts["p_1"].GetAsync(cancellationToken: Cancel);

        Assert.Equal("Bearer sapi_key_test", Assert.Single(server.Calls).Authorization);
        Assert.Null(Assert.Single(other.Calls).Authorization);
    }

    [Theory]
    [InlineData("http://api.example.com/v1")]
    [InlineData("api.example.com/v1")]
    [InlineData("ftp://api.example.com/v1")]
    public void RefusesABaseUrlThatWouldExposeTheKey(string baseUrl) =>
        Assert.Throws<ArgumentException>("baseUrl", () => SocialApiClientFactory.Create("sapi_key_test", baseUrl));

    [Fact]
    public void RefusesAnEmptyKey() =>
        Assert.Throws<ArgumentException>("apiKey", () => SocialApiClientFactory.Create(""));

    [Fact]
    public async Task DecodesUnknownEnumValuesUnknownFieldsAndNulls()
    {
        await using var server = await StubServer.Start(200, """
            {"id":"p_1","status":"status_from_the_future","text":null,"hidden":false,"retry_count":0,"queue_id":null,
             "created_at":"2026-03-14T09:00:00Z","field_from_the_future":1,
             "targets":[{"platform":"platform_from_the_future","status":"published"}]}
            """);

        var post = await server.Client().Posts["p_1"].GetAsync(cancellationToken: Cancel);

        Assert.Equal("p_1", post!.Id);
        Assert.Null(post.Status);
        Assert.Null(post.Text);
        Assert.Null(post.QueueId);
        Assert.Equal(new DateTimeOffset(2026, 3, 14, 9, 0, 0, TimeSpan.Zero), post.CreatedAt);
        Assert.Contains("field_from_the_future", post.AdditionalData.Keys);
        Assert.Null(Assert.Single(post.Targets!).Platform);
    }

    [Theory]
    [InlineData(404)] // in the spec for this call
    [InlineData(500)] // not in the spec
    public async Task SurfacesTheStatusAndTheErrorBody(int status)
    {
        await using var server = await StubServer.Start(status, NotFound);

        var error = await Assert.ThrowsAsync<ErrorResponse>(() => server.Client().Posts["p_1"].GetAsync(cancellationToken: Cancel));

        Assert.Equal(status, error.ResponseStatusCode);
        Assert.Equal("post.not_found", error.Error!.Code);
        Assert.Equal("Post not found", error.Message);
        Assert.Equal("req_1", error.RequestId);
        Assert.Single(server.Calls);
    }

    [Theory]
    [InlineData("text/html", "<html>Bad gateway</html>")]
    [InlineData("text/plain; charset=utf-8", "error code: 502")]
    [InlineData("application/json", "error code: 502")]
    public async Task SurfacesTheStatusOfAnErrorThatIsNotJson(string contentType, string body)
    {
        await using var server = await StubServer.Start(502, body, contentType);

        var error = await Assert.ThrowsAnyAsync<ApiException>(() => server.Client().Posts["p_1"].GetAsync(cancellationToken: Cancel));

        Assert.Equal(502, error.ResponseStatusCode);
    }

    [Fact]
    public async Task SendsOnlyTheFieldsThatAreSet()
    {
        await using var server = await StubServer.Start(200, Post);

        await server.Client().Posts["p_1"].PatchAsync(new UpdatePostRequest { Text = "new text" }, cancellationToken: Cancel);

        var call = Assert.Single(server.Calls);
        Assert.Equal("PATCH", call.Method);
        Assert.Equal("""{"text":"new text"}""", call.Body);
    }

    [Fact]
    public async Task SendsAnExplicitNull()
    {
        await using var server = await StubServer.Start(200, Post);

        await server.Client().Posts["p_1"].PatchAsync(new UpdatePostRequest { AdditionalData = { ["queue_id"] = null! } }, cancellationToken: Cancel);

        Assert.Equal("""{"queue_id":null}""", Assert.Single(server.Calls).Body);
    }

    [Fact]
    public async Task ConnectingAnOAuthAccountGivesTheAuthUrl()
    {
        await using var server = await StubServer.Start(202, """{"auth_url":"https://example.com/oauth","state":"s_1"}""");

        var result = await server.Client().Accounts.Connect.PostAsync(new ConnectRequest { Platform = Platform.Instagram }, cancellationToken: Cancel);

        Assert.Equal("https://example.com/oauth", result!.AuthUrl);
        Assert.Null(result.AccountId);
    }

    [Fact]
    public async Task DecodesIntegersAbove32Bits()
    {
        await using var server = await StubServer.Start(200, """{"used_bytes":5368709120}""");

        var usage = await server.Client().Media.Storage.GetAsync(cancellationToken: Cancel);

        Assert.Equal(5368709120L, usage!.UsedBytes);
    }

    [Fact]
    public async Task UploadsAFileAsMultipart()
    {
        await using var server = await StubServer.Start(201, """{"media_id":"m_1"}""");
        var body = new MultipartBody();
        body.AddOrReplacePart("file", "image/png", new MemoryStream("PNG content"u8.ToArray()), "photo.png");

        await server.Client().Media.Upload.PostAsync(body, cancellationToken: Cancel);

        var call = Assert.Single(server.Calls);
        Assert.StartsWith("multipart/form-data; boundary=", call.ContentType);
        Assert.Contains("name=\"file\"", call.Body);
        Assert.Contains("filename=\"photo.png\"", call.Body);
        Assert.Contains("Content-Type: image/png", call.Body);
        Assert.Contains("PNG content", call.Body);
    }

    [Theory]
    [InlineData(429)]
    [InlineData(503)]
    [InlineData(504)]
    public async Task SendsAWriteOnce(int status)
    {
        await using var server = await StubServer.Start(status, NotFound, headers: ("Retry-After", "0"));
        var client = server.Client();
        Func<Task>[] writes =
        [
            () => client.Posts.PostAsync(new CreatePostRequest { Text = "hi" }, cancellationToken: Cancel),
            () => client.Posts["p_1"].PatchAsync(new UpdatePostRequest { Text = "hi" }, cancellationToken: Cancel),
            () => client.Posts["p_1"].DeleteAsync(cancellationToken: Cancel),
        ];

        foreach (var write in writes)
        {
            var error = await Assert.ThrowsAsync<ErrorResponse>(write);
            Assert.Equal(status, error.ResponseStatusCode);
        }

        Assert.Equal(["POST", "PATCH", "DELETE"], server.Calls.Select(call => call.Method));
    }

    [Theory]
    [InlineData(429)]
    [InlineData(503)]
    [InlineData(504)]
    public async Task RetriesAReadTwiceThenSurfacesTheError(int status)
    {
        await using var server = await StubServer.Start(status, NotFound, headers: ("Retry-After", "0"));

        var error = await Assert.ThrowsAsync<ErrorResponse>(() => server.Client().Posts["p_1"].GetAsync(cancellationToken: Cancel));

        Assert.Equal(status, error.ResponseStatusCode);
        Assert.Equal("post.not_found", error.Error!.Code);
        Assert.Equal(3, server.Calls.Count);
    }

    [Fact]
    public async Task DoesNotWaitForALongRetryAfter()
    {
        await using var server = await StubServer.Start(429, NotFound, headers: ("Retry-After", "60"));

        var error = await Assert.ThrowsAsync<ErrorResponse>(() => server.Client(TimeSpan.FromSeconds(20)).Posts["p_1"].GetAsync(cancellationToken: Cancel));

        Assert.Equal(429, error.ResponseStatusCode);
        Assert.Single(server.Calls);
    }

    [Fact]
    public async Task StopsAtTheTimeout()
    {
        using var silent = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0); // accepts, never answers
        silent.Start();
        var client = SocialApiClientFactory.Create("sapi_key_test", $"http://{silent.LocalEndpoint}/v1", TimeSpan.FromMilliseconds(200));

        await Assert.ThrowsAsync<TaskCanceledException>(() => client.Posts["p_1"].GetAsync(cancellationToken: Cancel));
    }

    [Fact]
    public void GeneratedCodeHasNo32BitIntegers()
    {
        static bool HasInt(Type type) =>
            type == typeof(int) || type.IsArray && HasInt(type.GetElementType()!) || type.GetGenericArguments().Any(HasInt);

        var members = typeof(SocialApiClient).Assembly.GetTypes().Where(type => type.Namespace?.StartsWith("SocialApi") == true).SelectMany(type =>
            type.GetProperties().Where(property => property.DeclaringType == type).Select(property => (Name: $"{type}.{property.Name}", Type: property.PropertyType))
                .Concat(type.GetMethods().Where(method => method.DeclaringType == type).SelectMany(method => method.GetParameters())
                    .Select(parameter => (Name: $"{type}.{parameter.Member.Name}({parameter.Name})", Type: parameter.ParameterType))))
            .ToList();

        Assert.Contains(members, member => member.Type == typeof(long?));
        Assert.DoesNotContain(members, member => HasInt(member.Type));
    }
}
