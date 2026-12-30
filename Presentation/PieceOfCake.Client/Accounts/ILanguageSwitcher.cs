using PieceOfCake.Contracts.Common;

namespace PieceOfCake.Client.Accounts;

/// <summary>
/// The part of changing the language that differs per app: the web app has to load its page again.
/// </summary>
public interface ILanguageSwitcher
{
    /// <summary>
    /// The user chose another language just now.
    /// </summary>
    /// <param name="language">One of the <see cref="Languages"/>, or empty for the language of the browser or phone.</param>
    Task SwitchAsync(string? language);

    /// <summary>
    /// Shows the app in the language of the account that signed in, when it isn't already.
    /// </summary>
    /// <param name="language">One of the <see cref="Languages"/>, or empty for the language of the browser or phone.</param>
    Task FollowAsync(string? language);
}
