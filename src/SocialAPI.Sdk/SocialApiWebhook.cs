using System;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;

namespace SocialApi;

/// <summary>Verifies that a webhook delivery comes from SocialAPI.</summary>
public static class SocialApiWebhook
{
    /// <summary>The name of the header that holds the time of the delivery.</summary>
    public const string TimestampHeader = "X-SocialAPI-Timestamp";

    /// <summary>The name of the header that holds the signature of the delivery.</summary>
    public const string SignatureHeader = "X-SocialAPI-Signature-V2";

    /// <summary>How far the timestamp of a delivery may be from the current time when no tolerance is given: 5 minutes.</summary>
    public static readonly TimeSpan DefaultTolerance = TimeSpan.FromMinutes(5);

    /// <summary>Checks the signature and the timestamp of a webhook delivery against your endpoint secret.</summary>
    /// <param name="secret">The secret of the webhook endpoint.</param>
    /// <param name="body">The raw request body, before any JSON decoding.</param>
    /// <param name="timestamp">The value of the <see cref="TimestampHeader"/> header.</param>
    /// <param name="signature">The value of the <see cref="SignatureHeader"/> header.</param>
    /// <param name="tolerance">How far the timestamp may be from the current time. <see cref="DefaultTolerance"/> when left out or not positive.</param>
    /// <param name="now">The current time, for tests. The system clock by default.</param>
    /// <returns><see langword="true"/> when the delivery is valid.</returns>
    /// <exception cref="ArgumentException">The secret is empty.</exception>
    public static bool Verify(string secret, byte[] body, string? timestamp, string? signature, TimeSpan? tolerance = null, DateTimeOffset? now = null)
    {
        if (string.IsNullOrEmpty(secret))
        {
            throw new ArgumentException("The webhook secret is empty.", nameof(secret)); // anyone can sign with an empty secret
        }

        var allowed = tolerance > TimeSpan.Zero ? tolerance.Value : DefaultTolerance;
        // As a double, the difference with an extreme timestamp cannot overflow.
        if (!long.TryParse(timestamp, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var sentAt)
            || Math.Abs((double)(now ?? DateTimeOffset.UtcNow).ToUnixTimeSeconds() - sentAt) > allowed.TotalSeconds)
        {
            return false;
        }

        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
        var prefix = Encoding.UTF8.GetBytes(timestamp + ".");
        hmac.TransformBlock(prefix, 0, prefix.Length, null, 0);
        hmac.TransformFinalBlock(body, 0, body.Length);
        return FixedTimeEquals("sha256=" + BitConverter.ToString(hmac.Hash!).Replace("-", "").ToLowerInvariant(), signature ?? "");
    }

    // .NET Standard 2.0 has no CryptographicOperations.FixedTimeEquals.
    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.NoOptimization)]
    private static bool FixedTimeEquals(string expected, string actual)
    {
        if (expected.Length != actual.Length)
        {
            return false;
        }
        var difference = 0;
        for (var i = 0; i < expected.Length; i++)
        {
            difference |= expected[i] ^ actual[i];
        }
        return difference == 0;
    }
}
