namespace PieceOfCake.Core.Common.Resources;

public interface IEmailTexts
{
    public string ConfirmEmailSubject { get; }
    public string ResetPasswordSubject { get; }

    string ConfirmEmailBody (string code, int minutes);
    string ResetPasswordBody (string code, int minutes);
}
