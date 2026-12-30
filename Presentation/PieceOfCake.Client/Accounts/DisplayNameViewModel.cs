using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Localization;
using PieceOfCake.Client.Texts;

namespace PieceOfCake.Client.Accounts;

/// <summary>
/// Changes what others see instead of the email address of the user.
/// </summary>
public partial class DisplayNameViewModel(Session session, IStringLocalizer<AppTexts> texts) : ObservableObject
{
    [ObservableProperty]
    public partial string DisplayName { get; set; } = session.User?.DisplayName ?? "";

    [ObservableProperty]
    public partial string? Error { get; private set; }

    [ObservableProperty]
    public partial string? Status { get; private set; }

    [RelayCommand]
    private async Task SaveAsync()
    {
        (Error, Status) = (null, null);
        DisplayName = DisplayName.Trim();
        var result = await session.ChangeDisplayNameAsync(DisplayName.Length == 0 ? null : DisplayName);
        if (result.IsFailure)
            Error = result.Error.Text;
        else
            Status = texts[DisplayName.Length == 0 ? "DisplayNameRemoved" : "DisplayNameSaved"];
    }
}
