using AlRabee.Infrastructure.Identity;

namespace AlRabee.UnitTests.Identity;

public sealed class EmailVerificationTokensTests
{
    [Fact]
    public void Issued_token_is_random_and_digest_is_distinct_and_valid()
    {
        var clock = new MutableClock();
        var service = new EmailVerificationTokens(clock);
        var first = service.Issue();
        var second = service.Issue();
        Assert.Equal(64, first.Secret.Length);
        Assert.Equal(64, first.Digest.Length);
        Assert.NotEqual(first.Secret, first.Digest);
        Assert.NotEqual(first.Secret, second.Secret);
        Assert.NotEqual(first.Digest, second.Digest);
        Assert.Equal(clock.GetUtcNow().AddMinutes(30), first.ExpiresAt);
        Assert.True(service.Matches(first.Secret, first.Digest, first.ExpiresAt));
        Assert.False(service.Matches(second.Secret, first.Digest, first.ExpiresAt));
        Assert.DoesNotContain(first.Secret, first.ToString());
    }

    [Fact]
    public void Expiration_is_exclusive_and_malformed_input_fails_closed()
    {
        var clock = new MutableClock();
        var service = new EmailVerificationTokens(clock);
        var issued = service.Issue();
        Assert.False(service.Matches(null, issued.Digest, issued.ExpiresAt));
        Assert.False(service.Matches(issued.Secret, null, issued.ExpiresAt));
        Assert.False(service.Matches(new string('Z', 64), issued.Digest, issued.ExpiresAt));
        Assert.False(service.Matches(issued.Secret, new string('Z', 64), issued.ExpiresAt));
        clock.Now = issued.ExpiresAt.AddTicks(-1);
        Assert.True(service.Matches(issued.Secret, issued.Digest, issued.ExpiresAt));
        clock.Now = issued.ExpiresAt;
        Assert.False(service.Matches(issued.Secret, issued.Digest, issued.ExpiresAt));
    }

    private sealed class MutableClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }
}
