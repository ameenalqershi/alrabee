using AlRabee.Application.Identity.Sessions;
using AlRabee.Domain.Identity;
using AlRabee.Infrastructure.Identity;

namespace AlRabee.UnitTests.Identity;

public sealed class SessionPolicyTests
{
    [Fact]
    public void Lifetime_is_absolute_and_expiry_exclusive()
    {
        var start = DateTimeOffset.UnixEpoch;
        var end = start.Add(SessionPolicy.AbsoluteLifetime);
        Assert.False(SessionPolicy.IsActive(start, end, null, start.AddTicks(-1)));
        Assert.True(SessionPolicy.IsActive(start, end, null, start));
        Assert.False(SessionPolicy.IsActive(start, end, start, start));
        Assert.False(SessionPolicy.IsActive(start, end, null, end));
        Assert.Equal(end, SessionPolicy.AccessExpiresAt(end.AddMinutes(-1), end));
        Assert.Equal(start.AddMinutes(10), SessionPolicy.AccessExpiresAt(start, end));
    }

    [Fact]
    public void Tokens_are_random_type_separated_and_stored_as_digests()
    {
        var tokens = new OpaqueSessionTokens();
        var first = tokens.Issue();
        var next = tokens.Issue();
        Assert.NotEqual(first.AccessToken, next.AccessToken);
        Assert.NotEqual(first.RefreshToken, next.RefreshToken);
        Assert.Equal(64, first.AccessDigest.Length);
        Assert.Equal(first.AccessDigest, tokens.DigestOf(first.AccessToken, SessionTokenKind.Access));
        Assert.Equal(first.RefreshDigest, tokens.DigestOf(first.RefreshToken, SessionTokenKind.Refresh));
        Assert.Null(tokens.DigestOf(first.AccessToken, SessionTokenKind.Refresh));
        Assert.Null(tokens.DigestOf(first.RefreshToken, SessionTokenKind.Access));
        Assert.Null(tokens.DigestOf(first.AccessDigest, SessionTokenKind.Access));
        Assert.Null(tokens.DigestOf(null, SessionTokenKind.Access));
        Assert.Null(tokens.DigestOf("a_" + new string('Z', 64), SessionTokenKind.Access));
        Assert.Null(tokens.DigestOf(first.AccessToken, (SessionTokenKind)99));
        Assert.DoesNotContain(first.AccessToken, first.ToString());
    }
}
