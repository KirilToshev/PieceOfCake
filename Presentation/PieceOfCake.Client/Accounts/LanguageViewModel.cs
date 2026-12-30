using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace PieceOfCake.Client.Accounts;

/// <summary>
/// The language of the app, for someone who is signed in.
/// </summary>
public partial class LanguageViewModel(Session session) : ObservableObject
{
    /// <summary>
    /// What the user sees now: their own choice, or that of the browser or phone.
    /// </summary>
    public string Current => CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;

    [ObservableProperty]
    public partial string? Error { get; private set; }

    [RelayCommand]
    private async Task ChooseAsync(string language)
    {
        Error = null;
        var result = await session.ChooseLanguageAsync(language);
        if (result.IsFailure)
            Error = result.Error.Text;
    }
}
