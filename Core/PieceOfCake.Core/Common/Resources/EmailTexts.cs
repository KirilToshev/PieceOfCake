using Microsoft.Extensions.Localization;

namespace PieceOfCake.Core.Common.Resources;

public class EmailTexts : IEmailTexts
{
    private readonly IStringLocalizer<EmailTexts> _localizer;

    public EmailTexts (IStringLocalizer<EmailTexts> localizer)
    {
        _localizer = localizer;
    }

    public string ConfirmEmailSubject => GetString(nameof(ConfirmEmailSubject));

    public string ResetPasswordSubject => GetString(nameof(ResetPasswordSubject));

    public string ConfirmEmailBody (string code, int minutes) => string.Format(GetString(nameof(ConfirmEmailBody)), code, minutes);

    public string ResetPasswordBody (string code, int minutes) => string.Format(GetString(nameof(ResetPasswordBody)), code, minutes);

    private string GetString (string name) => _localizer[name]!;
}
