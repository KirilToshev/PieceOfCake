using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PieceOfCake.Client.Api;
using PieceOfCake.Contracts.AccountFeature;

namespace PieceOfCake.Client.Accounts;

public partial class RegisterViewModel(ApiClient api, Session session) : ObservableObject
{
    [ObservableProperty]
    public partial string Email { get; set; } = "";

    [ObservableProperty]
    public partial string Password { get; set; } = "";

    /// <summary>
    /// Optional. Without a name, others see the email address.
    /// </summary>
    [ObservableProperty]
    public partial string DisplayName { get; set; } = "";

    [ObservableProperty]
    public partial string? Error { get; private set; }

    /// <summary>
    /// The next step, once the account exists.
    /// </summary>
    [ObservableProperty]
    public partial ConfirmEmailViewModel? Confirmation { get; private set; }

    [RelayCommand]
    private async Task RegisterAsync()
    {
        Error = null;
        var credentials = new CredentialsDto(Email.Trim(), Password);
        var result = await api.PostAsync("api/account/register", new RegisterDto(credentials.Email, Password, DisplayName.Trim()));
        if (result.IsFailure)
        {
            Error = result.Error.Text;
            return;
        }

        Password = "";
        Confirmation = new ConfirmEmailViewModel(api, session, credentials);
    }
}
