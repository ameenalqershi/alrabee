using System.Text;
using AlRabee.Infrastructure.Authorization;

namespace AlRabee.UnitTests.Authorization;

public sealed class TotpVerifierTests
{
    // RFC 4226 public test seed; never use for real enrollment.
    private static readonly byte[] Seed = Encoding.ASCII.GetBytes("12345678901234567890");

    [Theory]
    [InlineData(0, "755224")]
    [InlineData(1, "287082")]
    [InlineData(2, "359152")]
    [InlineData(3, "969429")]
    [InlineData(4, "338314")]
    [InlineData(5, "254676")]
    public void Matches_published_hotp_vectors(long step, string expected) =>
        Assert.Equal(expected, TotpVerifier.Generate(Seed, step));

    [Fact]
    public void Adjacent_window_and_replay_are_bounded()
    {
        var now = DateTimeOffset.FromUnixTimeSeconds(300);
        Assert.Equal(9L, TotpVerifier.Match(Seed, TotpVerifier.Generate(Seed, 9), now, null));
        Assert.Equal(10L, TotpVerifier.Match(Seed, TotpVerifier.Generate(Seed, 10), now, 9));
        Assert.Equal(11L, TotpVerifier.Match(Seed, TotpVerifier.Generate(Seed, 11), now, 10));
        Assert.Null(TotpVerifier.Match(Seed, TotpVerifier.Generate(Seed, 10), now, 10));
        Assert.Null(TotpVerifier.Match(Seed, TotpVerifier.Generate(Seed, 8), now, null));
        Assert.Null(TotpVerifier.Match(Seed, TotpVerifier.Generate(Seed, 12), now, null));
        Assert.Null(TotpVerifier.Match(Seed, "abcdef", now, null));
        Assert.Null(TotpVerifier.Match([], "123456", now, null));
        Assert.Null(TotpVerifier.Match(Seed, null, now, null));
        Assert.Throws<ArgumentException>(() => TotpVerifier.Generate([], 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => TotpVerifier.Generate(Seed, -1));
    }
}
