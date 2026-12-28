using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CSharpFunctionalExtensions;
using PieceOfCake.Client.Api;
using PieceOfCake.Contracts.AccountFeature;

namespace PieceOfCake.Client.Accounts;

/// <summary>
/// Chooses a new password in two steps: ask for a code by email, and then type it with the new password.
/// </summary>
public partial class ForgotPasswordViewModel(ApiClient api, Session session) : ObservableObject
{
    [ObservableProperty]
    public partial string Email { get; set; } = "";

    [ObservableProperty]
    public partial string Code { get; set; } = "";

    [ObservableProperty]
    public partial string NewPassword { get; set; } = "";

    [ObservableProperty]
    public partial string? Error { get; private set; }

    /// <summary>
    /// The second step. Also when nobody has this address, because the API doesn't tell.
    /// </summary>
    [ObservableProperty]
    public partial bool IsCodeSent { get; private set; }

    [ObservableProperty]
    public partial bool IsNewCodeSent { get; private set; }

    [RelayCommand]
    private async Task SendCodeAsync()
    {
        (Error, IsNewCodeSent) = (null, false);
        var result = await api.PostAsync("api/account/forgot-password", new EmailDto(Email.Trim()));
        if (result.IsFailure)
        {
            Error = result.Error.Text;
            return;
        }

        IsNewCodeSent = IsCodeSent;
        IsCodeSent = true;
    }

    [RelayCommand]
    private async Task SavePasswordAsync()
    {
        (Error, IsNewCodeSent) = (null, false);
        var credentials = new CredentialsDto(Email.Trim(), NewPassword);
        var result = await api.PostAsync("api/account/reset-password", new PasswordResetDto(credentials.Email, Code.Trim(), NewPassword))
            .Bind(() => session.SignInAsync(credentials));
        Error = result.IsFailure ? result.Error.Text : null;
    }
}
