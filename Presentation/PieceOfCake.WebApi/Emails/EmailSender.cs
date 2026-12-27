using Azure.Security.KeyVault.Secrets;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;

namespace PieceOfCake.WebApi.Emails;

/// <summary>
/// Sends emails over SMTP, which every mail service supports.
/// </summary>
/// <param name="keyVault">Has the user name and password for the mail server. Without it, we don't sign in there.</param>
public class EmailSender(IOptions<EmailOptions> options, SecretClient? keyVault = null)
{
    public const string UserNameSecret = "Email--UserName";
    public const string PasswordSecret = "Email--Password";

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

        // Read for every email, so a new password works at once.
        KeyVaultSecret[] login = keyVault is null ? [] : await Task.WhenAll(
            ReadAsync(keyVault, UserNameSecret, timeout.Token), ReadAsync(keyVault, PasswordSecret, timeout.Token));

        using var client = new SmtpClient();
        var security = settings.UseTls ? SecureSocketOptions.StartTls : SecureSocketOptions.None;
        await client.ConnectAsync(settings.Host, settings.Port, security, timeout.Token);
        if (login is [var userName, var password])
            await client.AuthenticateAsync(userName.Value, password.Value, timeout.Token);
        await client.SendAsync(new SendRequest(message), timeout.Token);
        await client.DisconnectAsync(quit: true, timeout.Token);
    }

    private static async Task<KeyVaultSecret> ReadAsync (SecretClient keyVault, string name, CancellationToken cancellationToken) =>
        await keyVault.GetSecretAsync(name, cancellationToken: cancellationToken);
}
