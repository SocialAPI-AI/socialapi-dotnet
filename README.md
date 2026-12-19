# SocialAPI .NET SDK

Official .NET client for the [SocialAPI](https://social-api.ai) REST API. It targets .NET 8 and .NET Standard 2.0.

The package is not published yet. Once it is on NuGet, install it with:

```bash
dotnet add package SocialAPI.Sdk
```

```csharp
using SocialApi;

var client = SocialApiClientFactory.Create("sapi_key_...");
var brands = await client.Brands.GetAsync();
```

Create one client and reuse it for the life of your application. The API reference is at [docs.social-api.ai](https://docs.social-api.ai).

## Options

```csharp
var client = SocialApiClientFactory.Create(
    "sapi_key_...",
    baseUrl: "https://api.social-api.ai/v1",
    timeout: TimeSpan.FromMinutes(5));
```

A call times out after 100 seconds by default, retries included. Set a longer timeout to upload large files.

When the API answers a GET with 429, 503 or 504, the client sends it again, at most twice. It never retries any other method, so a post or a reply is not sent twice.

## Errors

An error response throws an `ErrorResponse` with the status code and the API's error body:

```csharp
using SocialApi.Models;

try
{
    var post = await client.Posts["p_1"].GetAsync();
}
catch (ErrorResponse error)
{
    Console.WriteLine($"{error.ResponseStatusCode} {error.Error?.Code}: {error.Message} (request {error.RequestId})");
}
```

Creating or publishing a post can also fail with status 422. That throws a `PostResponseError` with the fields of the post. An error that is not JSON throws an `ApiException`, the base class of the other two, from `Microsoft.Kiota.Abstractions`.

## Updating fields

Only the properties you set are sent. To send an explicit `null`, use `AdditionalData` with the JSON name of the field:

```csharp
using SocialApi.Models;

await client.Posts["p_1"].PatchAsync(new UpdatePostRequest { Text = "New text" });
await client.Posts["p_1"].PatchAsync(new UpdatePostRequest { AdditionalData = { ["queue_id"] = null! } });
```

## Uploading a file

```csharp
using Microsoft.Kiota.Abstractions;

using var file = File.OpenRead("photo.png");
var body = new MultipartBody();
body.AddOrReplacePart("file", "image/png", file, "photo.png");
var media = await client.Media.Upload.PostAsync(body);
```

## Verifying webhooks

With ASP.NET Core:

```csharp
using SocialApi;

app.MapPost("/webhooks/socialapi", async (HttpRequest request) =>
{
    using var body = new MemoryStream();
    await request.Body.CopyToAsync(body);
    var valid = SocialApiWebhook.Verify(
        "whsec_...",
        body.ToArray(),
        request.Headers[SocialApiWebhook.TimestampHeader],
        request.Headers[SocialApiWebhook.SignatureHeader]);
    return valid ? Results.Ok() : Results.Unauthorized();
});
```

Pass the raw request body. By default, `Verify` rejects a delivery whose timestamp is more than 5 minutes from the current time.

## Known limits

- An enum value that this version of the SDK does not know reads as `null`. Update the package to get new values.
- Method names follow the URL paths, not the operation names of the API reference: `GET /posts/{post_id}` is `client.Posts["..."].GetAsync()`, and `POST /accounts/connect` is `client.Accounts.Connect.PostAsync(...)`.

## How this package is built

`src/SocialAPI.Sdk/Generated` is generated from the API's OpenAPI spec by [Kiota](https://github.com/microsoft/kiota). Do not edit it: every release regenerates it. The other files are hand-written. Releases are fully automated by `.github/workflows/release.yml`, and versions follow semver from the spec diff.
