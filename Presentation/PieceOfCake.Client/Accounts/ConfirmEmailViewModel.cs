using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CSharpFunctionalExtensions;
using PieceOfCake.Client.Api;
using PieceOfCake.Contracts.AccountFeature;

namespace PieceOfCake.Client.Accounts;

/// <summary>
/// Confirms an email address with the code we sent to it, and then signs in.
/// A step of registering, and of signing in when that never happened.
/// </summary>
public partial class ConfirmEmailViewModel(ApiClient api, Session session, CredentialsDto credentials) : ObservableObject
{
    public string Email => credentials.Email;

    [ObservableProperty]
    public partial string Code { get; set; } = "";

    [ObservableProperty]
    public partial string? Error { get; private set; }

    [ObservableProperty]
    public partial bool IsNewCodeSent { get; private set; }

    [RelayCommand]
    private async Task ConfirmAsync()
    {
        (Error, IsNewCodeSent) = (null, false);
        var result = await api.PostAsync("api/account/confirm-email", new EmailConfirmDto(Email, Code.Trim()))
            .Bind(() => session.SignInAsync(credentials));
        Error = result.IsFailure ? result.Error.Text : null;
    }

    [RelayCommand]
    private async Task SendNewCodeAsync()
    {
        (Error, IsNewCodeSent) = (null, false);
        var result = await api.PostAsync("api/account/resend-confirmation", new EmailDto(Email));
        (Error, IsNewCodeSent) = result.IsFailure ? (result.Error.Text, false) : (null, true);
    }
}
