using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Kiota.Abstractions;
using SocialApi.Models;

namespace SocialApi.Tests;

// The README's C# examples, copied here so that the compiler checks them.
public class ReadmeExamples
{
    [Fact]
    public void EveryReadmeExampleIsCompiledInThisFile()
    {
        static string Normalize(string code) => Regex.Replace(Regex.Replace(code, @"^using [\w.]+;\s*$", "", RegexOptions.Multiline), @"\s+", " ").Trim();

        var readme = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "README.md"));
        var examples = Regex.Matches(readme, "```csharp(.*?)```", RegexOptions.Singleline).Select(match => Normalize(match.Groups[1].Value)).ToList();
        var source = Normalize(File.ReadAllText(ThisFile()));

        Assert.NotEmpty(examples);
        Assert.All(examples, example => Assert.Contains(example, source));
    }

    private static string ThisFile([CallerFilePath] string path = "") => path;

#pragma warning disable IDE0051, IDE0059 // compiled, never called
    private static async Task Start()
    {
        var client = SocialApiClientFactory.Create("sapi_key_...");
        var brands = await client.Brands.GetAsync();
    }

    private static void Options()
    {
        var client = SocialApiClientFactory.Create(
            "sapi_key_...",
            baseUrl: "https://api.social-api.ai/v1",
            timeout: TimeSpan.FromMinutes(5));
    }

    private static async Task Errors(SocialApiClient client)
    {
        try
        {
            var post = await client.Posts["p_1"].GetAsync();
        }
        catch (ErrorResponse error)
        {
            Console.WriteLine($"{error.ResponseStatusCode} {error.Error?.Code}: {error.Message} (request {error.RequestId})");
        }
    }

    private static async Task Update(SocialApiClient client)
    {
        await client.Posts["p_1"].PatchAsync(new UpdatePostRequest { Text = "New text" });
        await client.Posts["p_1"].PatchAsync(new UpdatePostRequest { AdditionalData = { ["queue_id"] = null! } });
    }

    private static async Task Upload(SocialApiClient client)
    {
        using var file = File.OpenRead("photo.png");
        var body = new MultipartBody();
        body.AddOrReplacePart("file", "image/png", file, "photo.png");
        var media = await client.Media.Upload.PostAsync(body);
    }

    private static void Webhooks(WebApplication app)
    {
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
    }
}
