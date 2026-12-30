using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Localization;
using PieceOfCake.Client.Api;
using PieceOfCake.Client.Texts;
using PieceOfCake.Contracts.AccountFeature;

namespace PieceOfCake.Client.Accounts;

/// <summary>
/// For someone who is signed in and knows the current password. Others use <see cref="ForgotPasswordViewModel"/>.
/// </summary>
public partial class ChangePasswordViewModel(ApiClient api, Session session, IStringLocalizer<AppTexts> texts) : ObservableObject
{
    public string Email => session.User?.Email ?? "";

    [ObservableProperty]
    public partial string CurrentPassword { get; set; } = "";

    [ObservableProperty]
    public partial string NewPassword { get; set; } = "";

    [ObservableProperty]
    public partial string? Error { get; private set; }

    [ObservableProperty]
    public partial string? Status { get; private set; }

    [RelayCommand]
    private async Task SaveAsync()
    {
        (Error, Status) = (null, null);
        var credentials = new CredentialsDto(Email, NewPassword);
        var result = await api.PutAsync("api/account/password", new PasswordUpdateDto(CurrentPassword, NewPassword));
        if (result.IsFailure)
        {
            Error = result.Error.Text;
            return;
        }

        // A new password ends every login within an hour, also this one. If signing in again fails,
        // the password has still changed, so that is no error. People then sign in themselves later.
        await session.SignInAsync(credentials);
        (CurrentPassword, NewPassword, Status) = ("", "", texts["PasswordChanged"]);
    }
}
