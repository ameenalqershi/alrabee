using AlRabee.Infrastructure.Identity;

namespace AlRabee.UnitTests.Identity;

public sealed class VerificationEmailOptionsTests
{
    [Fact]
    public void Disabled_configuration_requires_no_credentials() =>
        Assert.True(new VerificationEmailOptions().IsValid());

    [Fact]
    public void Enabled_configuration_requires_settings() =>
        Assert.False(new VerificationEmailOptions { Enabled = true }.IsValid());

    [Theory]
    [InlineData(0, "sender@example.invalid", false)]
    [InlineData(65536, "sender@example.invalid", false)]
    [InlineData(587, "Sender <sender@example.invalid>", false)]
    [InlineData(587, "sender@example.invalid", true)]
    public void Validates_port_and_exact_sender_address(int port, string from, bool valid)
    {
        var options = new VerificationEmailOptions
        {
            Enabled = true,
            Host = "smtp.example.invalid",
            Port = port,
            Username = "synthetic",
            Password = "synthetic-placeholder",
            From = from
        };
        Assert.Equal(valid, options.IsValid());
    }
}
