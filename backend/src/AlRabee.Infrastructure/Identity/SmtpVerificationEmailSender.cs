using System.Net;
using System.Net.Mail;
using AlRabee.Application.Identity;
using AlRabee.Application.Identity.Recovery;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace AlRabee.Infrastructure.Identity;

/// <summary>SMTP submission over mandatory STARTTLS. No delivery secrets in logs.</summary>
public sealed class SmtpVerificationEmailSender(IOptions<VerificationEmailOptions> options,
    ILogger<SmtpVerificationEmailSender> logger) : IVerificationEmailSender, IPasswordRecoverySender
{
    public Task<bool> TrySendAsync(string email, IssuedVerificationToken token, CancellationToken cancellationToken = default) =>
        SendAsync(email, token, false, cancellationToken);

    public Task<bool> TrySendRecoveryAsync(string email, IssuedVerificationToken token, CancellationToken cancellationToken) =>
        SendAsync(email, token, true, cancellationToken);

    private async Task<bool> SendAsync(string email, IssuedVerificationToken token, bool recovery, CancellationToken cancellationToken)
    {
        var settings = options.Value;
        if (!settings.Enabled)
            return false;
        using var message = new MailMessage(settings.From, email)
        {
            Subject = recovery ? "AlRabee — استعادة كلمة المرور" : "AlRabee — تأكيد البريد الإلكتروني",
            Body = (recovery ? "رمز استعادة كلمة المرور:\n" : "رمز تأكيد البريد الإلكتروني الخاص بك:\n") + token.Secret +
                "\nينتهي الرمز عند " + token.ExpiresAt.ToString("yyyy-MM-dd HH:mm 'UTC'", System.Globalization.CultureInfo.InvariantCulture) +
                ". إذا لم تطلب هذه العملية، تجاهل هذه الرسالة.",
            IsBodyHtml = false
        };
        using var client = new SmtpClient(settings.Host, settings.Port)
        {
            EnableSsl = true,
            UseDefaultCredentials = false,
            Credentials = new NetworkCredential(settings.Username, settings.Password),
            DeliveryMethod = SmtpDeliveryMethod.Network
        };
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        try
        {
            await client.SendMailAsync(message, timeout.Token);
            return true;
        }
        catch (SmtpException)
        {
            logger.LogWarning("Verification email submission failed; resend may be requested after cooldown.");
            return false;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("Verification email submission timed out.");
            return false;
        }
    }
}
