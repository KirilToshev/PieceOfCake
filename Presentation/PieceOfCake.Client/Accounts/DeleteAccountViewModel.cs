using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace PieceOfCake.Client.Accounts;

/// <summary>
/// Deletes the account of the user. That can't be undone, so it asks for the password first.
/// </summary>
public partial class DeleteAccountViewModel(Session session) : ObservableObject
{
    /// <summary>
    /// Administrators can't, so there is always one left. The API checks it again.
    /// </summary>
    public bool CanDelete => !session.IsAdmin;

    /// <summary>
    /// The second step, where people type their password. A browser can fill it in by itself,
    /// so with only one step, one wrong click would delete everything.
    /// </summary>
    [ObservableProperty]
    public partial bool IsConfirming { get; private set; }

    [ObservableProperty]
    public partial string Password { get; set; } = "";

    [ObservableProperty]
    public partial string? Error { get; private set; }

    [ObservableProperty]
    public partial bool IsDeleted { get; private set; }

    [RelayCommand]
    private void Ask() => (IsConfirming, Password, Error) = (true, "", null);

    [RelayCommand]
    private void Cancel() => (IsConfirming, Password, Error) = (false, "", null);

    [RelayCommand]
    private async Task DeleteAsync()
    {
        if (!IsConfirming)
            return;

        Error = null;
        var result = await session.DeleteAccountAsync(Password);
        Password = "";
        IsDeleted = result.IsSuccess;
        if (result.IsFailure)
            Error = result.Error.Text;
    }
}
