using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;

namespace PieceOfCake.WebApi.Emails;

/// <summary>
/// Sends emails over SMTP, which every mail service supports.
/// </summary>
public class EmailSender(IOptions<EmailOptions> options)
{
    // The person who asked for the email is waiting for our answer.
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    public async Task SendAsync (string to, string subject, string text, CancellationToken cancellationToken)
    {
        var settings = options.Value;
        if (string.IsNullOrEmpty(settings.Host) || string.IsNullOrEmpty(settings.From))
            throw new InvalidOperationException("There is no mail server. Fill in 'Email:Host' and 'Email:From'.");

        using var message = new MimeMessage();
        message.From.Add(MailboxAddress.Parse(settings.From));
        message.To.Add(new MailboxAddress(null, to));
        message.Subject = subject;
        message.Body = new TextPart("plain") { Text = text };

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(Timeout);

        using var client = new SmtpClient();
        var security = settings.UseTls ? SecureSocketOptions.StartTls : SecureSocketOptions.None;
        await client.ConnectAsync(settings.Host, settings.Port, security, timeout.Token);
        if (!string.IsNullOrEmpty(settings.UserName))
            await client.AuthenticateAsync(settings.UserName, settings.Password ?? "", timeout.Token);
        await client.SendAsync(new SendRequest(message), timeout.Token);
        await client.DisconnectAsync(quit: true, timeout.Token);
    }
}
