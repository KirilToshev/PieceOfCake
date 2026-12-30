using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using PieceOfCake.Client.Accounts;
using PieceOfCake.Contracts.Common;

namespace PieceOfCake.WebApi.Tests;

/// <summary>
/// Choosing the language of the web app, against the real API.
/// </summary>
[Collection(ApiCollection.Name)]
public class WebAppLanguageTests(ApiFixture api)
{
    private const string Password = "Correct-horse-1";

    private static void UseLanguage(string culture) =>
        CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(culture);

    /// <summary>
    /// Asks for the page like a browser does.
    /// </summary>
    /// <returns>The language of the page, which is also the one of the web app.</returns>
    private async Task<string> OpenPage(FakeBrowser browser, string browserLanguage)
    {
        var client = api.CreateClient();
        client.DefaultRequestHeaders.Add("Accept-Language", browserLanguage);
        client.DefaultRequestHeaders.Add("Cookie", browser.Cookies);
        return Regex.Match(await client.GetStringAsync("/"), @"<html lang=""(\w+)""").Groups[1].Value;
    }

    private async Task<string> RegisterNewUser()
    {
        var email = $"{Guid.NewGuid():N}@example.com";
        await api.RegisterAndLogin(email);
        return email;
    }

    /// <returns>The error, if there is one.</returns>
    private static async Task<string?> Choose(IServiceProvider app, string language)
    {
        var flags = app.GetRequiredService<LanguageViewModel>();
        await flags.ChooseCommand.ExecuteAsync(language);
        return flags.Error;
    }

    [Fact]
    public async Task Chosen_Language_Should_Replace_The_One_Of_The_Browser_On_Every_Device()
    {
        UseLanguage("en-US");
        var email = await RegisterNewUser();
        var (browser, http) = (new FakeBrowser(), api.CreateClient());
        await using var app = WebAppTests.NewWebApp(http, browser);
        Assert.Null(await WebAppTests.SignIn(app, email, Password));
        Assert.Equal((0, "en"), (browser.Reloads, app.GetRequiredService<LanguageViewModel>().Current));

        Assert.Null(await Choose(app, Languages.Bulgarian));
        Assert.Equal((1, "bg"), (browser.Reloads, await OpenPage(browser, "en-US,en;q=0.9")));

        // The app starts again, and doesn't load the page a second time.
        UseLanguage("bg");
        await using var restarted = WebAppTests.NewWebApp(http, browser);
        Assert.True((await restarted.GetRequiredService<Session>().LoadAsync()).IsSuccess);
        Assert.Equal((1, "bg"), (browser.Reloads, restarted.GetRequiredService<LanguageViewModel>().Current));

        UseLanguage("en-US");
        var otherBrowser = new FakeBrowser();
        await using var otherDevice = WebAppTests.NewWebApp(api.CreateClient(), otherBrowser);
        Assert.Null(await WebAppTests.SignIn(otherDevice, email, Password));
        Assert.Equal((1, "bg"), (otherBrowser.Reloads, await OpenPage(otherBrowser, "en-US,en;q=0.9")));

        UseLanguage("bg");
        Assert.Null(await Choose(restarted, Languages.English));
        Assert.Equal((2, "en"), (browser.Reloads, await OpenPage(browser, "bg-BG,bg;q=0.9")));
    }

    [Fact]
    public async Task Browser_Should_Decide_Again_For_Someone_Who_Never_Chose()
    {
        UseLanguage("en-US");
        var browser = new FakeBrowser();
        await using var app = WebAppTests.NewWebApp(api.CreateClient(), browser);
        await WebAppTests.SignIn(app, await RegisterNewUser(), Password);
        Assert.Null(await Choose(app, Languages.Bulgarian));
        await app.GetRequiredService<Session>().SignOutAsync();
        Assert.Equal("bg", await OpenPage(browser, "en-US"));

        UseLanguage("bg");
        Assert.Null(await WebAppTests.SignIn(app, await RegisterNewUser(), Password));

        Assert.Equal((2, "en"), (browser.Reloads, await OpenPage(browser, "en-US")));
    }

    /// <summary>
    /// The cookie is there already then, but this page still shows the old language.
    /// </summary>
    [Fact]
    public async Task Choice_Should_Also_Work_After_The_Same_One_In_Another_Tab()
    {
        UseLanguage("en-US");
        var email = await RegisterNewUser();
        var (browser, http) = (new FakeBrowser(), api.CreateClient());
        await using var app = WebAppTests.NewWebApp(http, browser);
        await using var otherTab = WebAppTests.NewWebApp(http, browser);
        await WebAppTests.SignIn(app, email, Password);

        Assert.Null(await Choose(app, Languages.Bulgarian));
        Assert.Null(await Choose(otherTab, Languages.Bulgarian));

        Assert.Equal(2, browser.Reloads);
    }

    [Fact]
    public async Task Page_Should_Not_Load_Again_Without_A_Reason()
    {
        UseLanguage("en-US");
        var email = await RegisterNewUser();
        var browser = new FakeBrowser();
        await using var app = WebAppTests.NewWebApp(api.CreateClient(), browser);
        await WebAppTests.SignIn(app, email, Password);

        // The language is the same, but now it is the user's own choice.
        Assert.Null(await Choose(app, Languages.English));
        Assert.Equal((0, "en"), (browser.Reloads, await OpenPage(browser, "bg-BG,bg;q=0.9")));

        Assert.Equal("This language isn't available. Choose one of these: en, bg.", await Choose(app, "fr"));
        Assert.Equal(0, browser.Reloads);

        // It would load the page forever, because that stays in English.
        Assert.Null(await Choose(app, Languages.Bulgarian));
        var strictBrowser = new FakeBrowser { RefusesCookies = true };
        await using var strictApp = WebAppTests.NewWebApp(api.CreateClient(), strictBrowser);
        Assert.Null(await WebAppTests.SignIn(strictApp, email, Password));
        Assert.Equal(0, strictBrowser.Reloads);
    }
}
