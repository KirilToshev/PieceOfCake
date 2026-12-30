using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using PieceOfCake.Client.Accounts;

namespace PieceOfCake.Web.Accounts;

/// <summary>
/// The browser keeps the language in a cookie, which it also sends when it asks for a page. So the server knows it without
/// the database, and starts the web app in that language. See UseRequestLocalization in the Web API.
/// </summary>
public class BrowserLanguage(IJSRuntime js, NavigationManager navigation) : ILanguageSwitcher
{
    /// <summary>
    /// The name that ASP.NET Core looks for.
    /// </summary>
    private const string CookieName = ".AspNetCore.Culture";

    private const int OneYear = 365 * 24 * 60 * 60;

    public async Task SwitchAsync(string? language)
    {
        var cookie = ToCookie(language);
        try
        {
            await js.SetValueAsync("document.cookie", cookie is null
                ? $"{CookieName}=; path=/; max-age=0"
                : $"{cookie}; path=/; max-age={OneYear}; samesite=lax");
        }
        catch (JSException)
        {
            // The browser doesn't allow it. The app still works, in the language it has.
            return;
        }

        // The texts and dates of an app that is running can't change, so it has to start again.
        // That doesn't help when the browser refuses the cookie.
        if (CultureInfo.CurrentUICulture.TwoLetterISOLanguageName != language && await ReadCookieAsync() == cookie)
            navigation.Refresh(forceReload: true);
    }

    public async Task FollowAsync(string? language)
    {
        // With the right cookie, the page is already in the best language the server has.
        // Loading it again wouldn't change that, and would go on forever.
        if (await ReadCookieAsync() != ToCookie(language))
            await SwitchAsync(language);
    }

    private static string? ToCookie(string? language) =>
        language is null ? null : $"{CookieName}={Uri.EscapeDataString($"c={language}|uic={language}")}";

    private async Task<string?> ReadCookieAsync()
    {
        try
        {
            var cookies = await js.GetValueAsync<string>("document.cookie");
            return cookies.Split("; ").FirstOrDefault(x => x.StartsWith($"{CookieName}="));
        }
        catch (JSException)
        {
            return null;
        }
    }
}
