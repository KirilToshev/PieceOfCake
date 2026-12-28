using System.Net;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PieceOfCake.Client.Api;
using PieceOfCake.Contracts.AccountFeature;

namespace PieceOfCake.Client.Accounts;

public partial class LoginViewModel(ApiClient api, Session session) : ObservableObject
{
    [ObservableProperty]
    public partial string Email { get; set; } = "";

    [ObservableProperty]
    public partial string Password { get; set; } = "";

    [ObservableProperty]
    public partial string? Error { get; private set; }

    /// <summary>
    /// The next step, for people who registered but never typed the code from the email.
    /// </summary>
    [ObservableProperty]
    public partial ConfirmEmailViewModel? Confirmation { get; private set; }

    [RelayCommand]
    private async Task SignInAsync()
    {
        Error = null;
        var credentials = new CredentialsDto(Email.Trim(), Password);
        var result = await session.SignInAsync(credentials);
        Password = "";
        if (result.IsSuccess)
            return;

        // The API only answers this when the password is right, but the address isn't confirmed.
        if (result.Error.Status == HttpStatusCode.Forbidden)
            Confirmation = new ConfirmEmailViewModel(api, session, credentials);
        else
            Error = result.Error.Text;
    }
}
