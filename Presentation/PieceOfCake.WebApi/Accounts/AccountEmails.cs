using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using PieceOfCake.Core.Common.Resources;
using PieceOfCake.DAL.Identity;
using PieceOfCake.WebApi.Emails;

namespace PieceOfCake.WebApi.Accounts;

/// <summary>
/// The emails with a code, in the language of the request.
/// </summary>
public class AccountEmails(
    EmailSender emailSender, UserManager<User> userManager, IOptions<EmailCodeOptions> codeOptions, IResources resources)
{
    private int Minutes => (int)codeOptions.Value.Lifespan.TotalMinutes;

    public async Task SendConfirmationAsync (User user, CancellationToken cancellationToken)
    {
        var code = await userManager.GenerateEmailConfirmationTokenAsync(user);
        var texts = resources.EmailTexts;
        await emailSender.SendAsync(user.Email!, texts.ConfirmEmailSubject, texts.ConfirmEmailBody(code, Minutes), cancellationToken);
    }

    public async Task SendPasswordResetAsync (User user, CancellationToken cancellationToken)
    {
        var code = await userManager.GeneratePasswordResetTokenAsync(user);
        var texts = resources.EmailTexts;
        await emailSender.SendAsync(user.Email!, texts.ResetPasswordSubject, texts.ResetPasswordBody(code, Minutes), cancellationToken);
    }
}
