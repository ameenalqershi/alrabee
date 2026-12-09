using System.Security.Cryptography.X509Certificates;
using AlRabee.Infrastructure.Identity;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace AlRabee.SmtpTests;

public sealed class SmtpDeliveryTests
{
    [Fact]
    public async Task Sends_real_message_via_starttls_and_authentication()
    {
        var certPath = Environment.GetEnvironmentVariable("ALRABEE_SMTP_TEST_CERT")
            ?? throw new InvalidOperationException("Run the dedicated isolated SMTP qualification workflow.");
        var keyPath = Environment.GetEnvironmentVariable("ALRABEE_SMTP_TEST_KEY")
            ?? throw new InvalidOperationException("Missing test certificate key.");
        using var certificate = X509Certificate2.CreateFromPemFile(certPath, keyPath);
        await using var server = new LoopbackSmtpServer(certificate);
        var token = new EmailVerificationTokens(TimeProvider.System).Issue();
        Assert.True(await Sender(server.Port).TrySendAsync("receiver@example.invalid", token));
        await server.Completion.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.True(server.UsedTls);
        Assert.True(server.AuthenticationSeen);
        Assert.Contains("receiver@example.invalid", server.Recipient);
        Assert.NotNull(server.Message);
        // MailMessage may encode the Arabic body as base64 or quoted-printable.
        Assert.Contains("Content-Type: text/plain", server.Message, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(token.Digest, server.Message);
    }

    [Fact]
    public async Task Refuses_server_without_starttls_before_auth_or_message()
    {
        await using var server = new LoopbackSmtpServer(null);
        var token = new EmailVerificationTokens(TimeProvider.System).Issue();
        Assert.False(await Sender(server.Port).TrySendAsync("receiver@example.invalid", token));
        await server.Completion.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.False(server.UsedTls);
        Assert.False(server.AuthenticationSeen);
        Assert.Null(server.Message);
    }

    private static SmtpVerificationEmailSender Sender(int port) => new(Options.Create(new VerificationEmailOptions
    {
        Enabled = true,
        Host = "localhost",
        Port = port,
        From = "sender@example.invalid",
        Username = "synthetic-user",
        Password = "synthetic-placeholder"
    }), NullLogger<SmtpVerificationEmailSender>.Instance);
}
