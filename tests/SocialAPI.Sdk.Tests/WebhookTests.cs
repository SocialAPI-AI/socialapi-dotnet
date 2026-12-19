namespace SocialApi.Tests;

public class WebhookTests
{
    // Reference vector shared by every SDK: HMAC-SHA256("whsec_test", "1700000000." + body).
    private const string Secret = "whsec_test";
    private const string Timestamp = "1700000000";
    private const string Signature = "sha256=a1c084394bcdc1743e02d34447378108cde7b6ac0c963bd211e97ba76bb3f3bf";
    private static readonly byte[] Body = """{"event":"comment.received"}"""u8.ToArray();
    private static readonly DateTimeOffset SentAt = DateTimeOffset.FromUnixTimeSeconds(1700000000);

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(5)]
    [InlineData(-5)]
    public void AcceptsAValidDelivery(int minutesLater) =>
        Assert.True(SocialApiWebhook.Verify(Secret, Body, Timestamp, Signature, now: SentAt.AddMinutes(minutesLater)));

    [Fact]
    public void RejectsAWrongSecret() =>
        Assert.False(SocialApiWebhook.Verify("wrong", Body, Timestamp, Signature, now: SentAt));

    [Fact]
    public void RejectsATamperedBody() =>
        Assert.False(SocialApiWebhook.Verify(Secret, "{}"u8.ToArray(), Timestamp, Signature, now: SentAt));

    [Theory]
    [InlineData(6)]
    [InlineData(-6)]
    public void RejectsATimestampOutsideTheTolerance(int minutesLater) =>
        Assert.False(SocialApiWebhook.Verify(Secret, Body, Timestamp, Signature, now: SentAt.AddMinutes(minutesLater)));

    [Fact]
    public void ComparesWithTheCurrentTimeByDefault()
    {
        Assert.False(SocialApiWebhook.Verify(Secret, Body, Timestamp, Signature));
        Assert.True(SocialApiWebhook.Verify(Secret, Body, Timestamp, Signature, TimeSpan.FromDays(36500)));
    }

    [Fact]
    public void UsesTheGivenTolerance()
    {
        Assert.True(SocialApiWebhook.Verify(Secret, Body, Timestamp, Signature, TimeSpan.FromMinutes(10), SentAt.AddMinutes(6)));
        Assert.False(SocialApiWebhook.Verify(Secret, Body, Timestamp, Signature, TimeSpan.FromMinutes(1), SentAt.AddMinutes(2)));
        Assert.True(SocialApiWebhook.Verify(Secret, Body, Timestamp, Signature, TimeSpan.Zero, SentAt.AddMinutes(1)));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("yesterday")]
    [InlineData("9223372036854775807")]
    [InlineData("-9223372036854775808")]
    [InlineData("99999999999999999999")]
    public void RejectsAMissingOrMalformedTimestamp(string? timestamp) =>
        Assert.False(SocialApiWebhook.Verify(Secret, Body, timestamp, Signature, now: SentAt));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("sha256=")]
    [InlineData("a1c084394bcdc1743e02d34447378108cde7b6ac0c963bd211e97ba76bb3f3bf")]
    [InlineData("sha256=a1c084394bcdc1743e02d34447378108cde7b6ac0c963bd211e97ba76bb3f3be")]
    public void RejectsAMissingOrWrongSignature(string? signature) =>
        Assert.False(SocialApiWebhook.Verify(Secret, Body, Timestamp, signature, now: SentAt));

    [Fact]
    public void RefusesAnEmptySecret() =>
        Assert.Throws<ArgumentException>(() => SocialApiWebhook.Verify("", Body, Timestamp, Signature));
}
