using System.Net;
using System.Net.Http.Headers;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Endpoints;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using PieceOfCake.Client;
using PieceOfCake.Client.Accounts;
using PieceOfCake.Client.Dishes;
using PieceOfCake.DAL.Identity;
using PieceOfCake.Web.Accounts;

namespace PieceOfCake.WebApi.Tests;

/// <summary>
/// The web app without a browser: whether everything it needs is served, and its logic against the real API.
/// </summary>
[Collection(ApiCollection.Name)]
public class WebAppTests(ApiFixture api)
{
    /// <summary>
    /// What the web app registers in its own Program.cs.
    /// </summary>
    internal static ServiceProvider NewWebApp(HttpClient http, FakeBrowser? browser = null)
    {
        browser ??= new FakeBrowser();
        return new ServiceCollection()
            .AddLogging()
            .AddSingleton(http)
            .AddSingleton<IJSRuntime>(browser)
            .AddSingleton<NavigationManager>(browser)
            .AddSingleton<ILoginMethod, CookieLogin>()
            .AddSingleton<ILanguageSwitcher, BrowserLanguage>()
            .AddClient()
            .BuildServiceProvider();
    }

    internal static async Task<string?> SignIn(IServiceProvider app, string email, string password)
    {
        var login = app.GetRequiredService<LoginViewModel>();
        (login.Email, login.Password) = (email, password);
        await login.SignInCommand.ExecuteAsync(null);
        Assert.Empty(login.Password);
        return login.Error;
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/dishes")]
    [InlineData("/dishes/new")]
    [InlineData("/dishes/7d9f3c1e-0b52-4a7e-9c55-2f6a1d0e8b34")]
    [InlineData("/menus")]
    [InlineData("/menus/7d9f3c1e-0b52-4a7e-9c55-2f6a1d0e8b34")]
    [InlineData("/menus/new")]
    [InlineData("/menus/7d9f3c1e-0b52-4a7e-9c55-2f6a1d0e8b34/edit")]
    [InlineData("/products")]
    [InlineData("/reviews")]
    [InlineData("/meal-types")]
    [InlineData("/measure-units")]
    [InlineData("/users")]
    [InlineData("/account")]
    [InlineData("/account/deleted")]
    [InlineData("/register")]
    [InlineData("/register?invitation=0123456789abcdef0123456789abcdef")]
    [InlineData("/invitation/0123456789abcdef0123456789abcdef")]
    [InlineData("/an/unknown/page")]
    public async Task Page_And_Its_Files_Should_Be_Open(string url)
    {
        var client = api.CreateClient();
        var response = await client.GetAsync(url);
        var page = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var files = Regex.Matches(page, """(?:src|href)="([^"/][^"]*)"|: "\./([^"]+)""").Select(x => x.Groups[1].Value + x.Groups[2].Value)
            .Distinct().ToList();
        Assert.Contains(files, x => x.StartsWith("app."));
        // Blazor adds this one itself, and the web app doesn't start without it.
        Assert.Contains(files, x => x.StartsWith("_framework/resource-collection."));
        foreach (var file in files)
            Assert.True((await client.GetAsync($"/{file}")).IsSuccessStatusCode, file);
    }

    /// <summary>
    /// Blazor gives the web app the same language as this page.
    /// </summary>
    [Theory]
    [InlineData("bg-BG,bg;q=0.9,en;q=0.8", "bg")]
    [InlineData("bg", "bg")]
    [InlineData("en-GB,bg;q=0.9", "en")]
    [InlineData("fr-FR", "en")]
    public async Task Page_Should_Use_The_Language_Of_The_Browser(string language, string expected)
    {
        var client = api.CreateClient();
        client.DefaultRequestHeaders.Add("Accept-Language", language);

        Assert.Contains($"<html lang=\"{expected}\"", await client.GetStringAsync("/"));
    }

    /// <summary>
    /// The Web API doesn't know the policies of the app, so a page with one would give an error 500.
    /// </summary>
    [Fact]
    public void Server_Should_Leave_The_Rules_Of_The_Pages_To_The_App()
    {
        var pages = api.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .Where(x => x.Metadata.GetMetadata<ComponentTypeMetadata>() is not null).ToList();

        Assert.NotEmpty(pages);
        Assert.All(pages, x => Assert.Empty(x.Metadata.OfType<IAuthorizeData>()));
    }

    [Theory]
    [InlineData("/api")]
    [InlineData("/api/unknown")]
    public async Task Unknown_Address_Of_The_Api_Should_Not_Be_A_Page(string url)
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.CreateClient().GetAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await api.CreateSignedInClient(ApiFixture.NoClaims).GetAsync(url)).StatusCode);
    }

    [Fact]
    public async Task User_Should_Sign_In_See_The_Dishes_And_Sign_Out()
    {
        var email = $"{Guid.NewGuid():N}@example.com";
        var owner = api.CreateClient();
        owner.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", (await api.RegisterAndLogin(email)).AccessToken);
        foreach (var name in new[] { "Tomato soup", "Apple pie" })
            (await owner.PostAsJsonAsync("/api/dishes", await api.NewDish(name))).EnsureSuccessStatusCode();
        await using var app = NewWebApp(api.CreateClient());
        var session = app.GetRequiredService<Session>();
        var dishes = app.GetRequiredService<DishListViewModel>();

        Assert.True((await session.LoadAsync()).IsFailure);
        Assert.Contains("is wrong", await SignIn(app, email, "Wrong-password-1"));
        Assert.Null(session.User);
        await dishes.LoadCommand.ExecuteAsync(null);
        Assert.Equal("Sign in first.", dishes.Error);

        Assert.Null(await SignIn(app, $" {email} ", "Correct-horse-1"));
        Assert.Equal(email, session.User?.Email);
        await dishes.LoadCommand.ExecuteAsync(null);
        Assert.Null(dishes.Error);
        Assert.Equal(["Apple pie", "Tomato soup"], dishes.Dishes.Select(x => x.Name));

        // The user's own dish is there at once, and the public one after the search.
        dishes.Search = " TOMATO ";
        Assert.Equal("Tomato soup", Assert.Single(dishes.Dishes).Name);
        await dishes.Searching;
        Assert.Equal(["Tomato soup", "Spaghetti with tomato sauce"], dishes.Dishes.Select(x => x.Name));

        Assert.True((await session.SignOutAsync()).IsSuccess);
        Assert.Null(session.User);
        Assert.True((await session.LoadAsync()).IsFailure);
    }

    /// <summary>
    /// With the cookie, the pages would need the database to read it. See AddAccounts.
    /// </summary>
    [Fact]
    public async Task Browser_Should_Only_Send_The_Cookie_To_The_Api()
    {
        var email = $"{Guid.NewGuid():N}@example.com";
        await api.RegisterAndLogin(email);

        var response = await api.CreateClient().PostAsJsonAsync("/api/account/login?useCookies=true", new { email, password = "Correct-horse-1" });

        var cookie = Assert.Single(response.Headers.GetValues("Set-Cookie"));
        Assert.Contains("path=/api;", cookie);
        Assert.Contains("httponly", cookie);
    }

    [Fact]
    public async Task User_Should_Be_Signed_Out_When_The_Login_Expires()
    {
        var email = $"{Guid.NewGuid():N}@example.com";
        await api.RegisterAndLogin(email);
        var http = api.CreateClient();
        await using var app = NewWebApp(http);
        var session = app.GetRequiredService<Session>();
        await SignIn(app, email, "Correct-horse-1");
        var changes = 0;
        session.Changed += () => changes++;

        // Ends the login without telling the app.
        await http.PostAsync("/api/account/logout", null);
        Assert.NotNull(session.User);
        await app.GetRequiredService<DishListViewModel>().LoadCommand.ExecuteAsync(null);

        Assert.Null(session.User);
        Assert.Equal(1, changes);
    }

    [Theory]
    [InlineData(ApiFixture.NoClaims, false, false, false)]
    [InlineData(Claims.CanReview, false, false, false)]
    [InlineData(Claims.CanEdit, true, false, false)]
    [InlineData(Roles.Admin, true, true, false)]
    [InlineData(ApiFixture.FirstAdmin, true, true, true)]
    public async Task App_Should_Know_What_The_User_May_Do(string access, bool canEdit, bool isAdmin, bool canManageAdmin)
    {
        await using var app = NewWebApp(api.CreateClient());

        Assert.Null(await SignIn(app, $"test-{access}@example.com", "Correct-horse-1"));

        var session = app.GetRequiredService<Session>();
        Assert.Equal((canEdit, isAdmin, canManageAdmin), (session.User?.CanEdit, session.IsAdmin, session.User?.CanManageAdmin));
        Assert.Equal(isAdmin, app.GetRequiredService<DishListViewModel>().CanIncludePrivate);
    }

    private async Task<string> ReadCode(string email) => (await api.GetEmails(email))[0].Code;

    private static string OtherThan(string code) => code == "000000" ? "111111" : "000000";

    [Fact]
    public async Task New_User_Should_Register_Confirm_The_Address_And_Be_Signed_In()
    {
        var email = $"{Guid.NewGuid():N}@example.com";
        await using var app = NewWebApp(api.CreateClient());
        var register = app.GetRequiredService<RegisterViewModel>();

        (register.Email, register.Password) = ($" {email} ", "short");
        await register.RegisterCommand.ExecuteAsync(null);
        Assert.Contains("at least 6 characters", register.Error);
        Assert.Null(register.Confirmation);

        (register.Password, register.DisplayName) = ("Correct-horse-1", " Anna ");
        await register.RegisterCommand.ExecuteAsync(null);
        Assert.Null(register.Error);
        Assert.Empty(register.Password);
        var confirmation = register.Confirmation!;
        Assert.Equal(email, confirmation.Email);

        var firstCode = await ReadCode(email);
        confirmation.Code = OtherThan(firstCode);
        await confirmation.ConfirmCommand.ExecuteAsync(null);
        Assert.Contains("code is wrong", confirmation.Error);

        await confirmation.SendNewCodeCommand.ExecuteAsync(null);
        Assert.True(confirmation.IsNewCodeSent);
        Assert.Null(confirmation.Error);

        confirmation.Code = $" {await ReadCode(email)} ";
        await confirmation.ConfirmCommand.ExecuteAsync(null);
        Assert.Null(confirmation.Error);
        Assert.False(confirmation.IsNewCodeSent);
        var user = app.GetRequiredService<Session>().User!;
        Assert.Equal((email, "Anna"), (user.Email, user.DisplayName));
    }

    [Fact]
    public async Task User_Should_Confirm_The_Address_Later_When_Signing_In()
    {
        var email = $"{Guid.NewGuid():N}@example.com";
        await using var app = NewWebApp(api.CreateClient());
        var register = app.GetRequiredService<RegisterViewModel>();
        (register.Email, register.Password) = (email, "Correct-horse-1");
        await register.RegisterCommand.ExecuteAsync(null);

        var login = app.GetRequiredService<LoginViewModel>();
        (login.Email, login.Password) = (email, "Wrong-password-1");
        await login.SignInCommand.ExecuteAsync(null);
        Assert.Null(login.Confirmation);

        login.Password = "Correct-horse-1";
        await login.SignInCommand.ExecuteAsync(null);
        Assert.Null(login.Error);
        login.Confirmation!.Code = await ReadCode(email);
        await login.Confirmation.ConfirmCommand.ExecuteAsync(null);

        Assert.Equal(email, app.GetRequiredService<Session>().User?.Email);
    }

    [Fact]
    public async Task User_Should_Choose_A_New_Password_And_Be_Signed_In()
    {
        var email = $"{Guid.NewGuid():N}@example.com";
        await api.RegisterAndLogin(email);
        await using var app = NewWebApp(api.CreateClient());
        var forgot = app.GetRequiredService<ForgotPasswordViewModel>();

        forgot.Email = $" {email} ";
        await forgot.SendCodeCommand.ExecuteAsync(null);
        Assert.True(forgot.IsCodeSent);
        Assert.False(forgot.IsNewCodeSent);
        await forgot.SendCodeCommand.ExecuteAsync(null);
        Assert.True(forgot.IsNewCodeSent);

        (forgot.Code, forgot.NewPassword) = (await ReadCode(email), "short");
        await forgot.SavePasswordCommand.ExecuteAsync(null);
        Assert.Contains("at least 6 characters", forgot.Error);

        // The code still works after a password that was refused.
        forgot.NewPassword = "Another-password-2";
        await forgot.SavePasswordCommand.ExecuteAsync(null);
        Assert.Null(forgot.Error);
        Assert.Equal(email, app.GetRequiredService<Session>().User?.Email);

        await using var otherApp = NewWebApp(api.CreateClient());
        Assert.Contains("is wrong", await SignIn(otherApp, email, "Correct-horse-1"));
        Assert.Null(await SignIn(otherApp, email, "Another-password-2"));
    }

    [Theory]
    [InlineData(null, "The server can't be reached.")]
    [InlineData("<html>Bad gateway</html>", "Something went wrong.")]
    public async Task Broken_Connection_Should_Be_Explained(string? answer, string expected)
    {
        await using var app = NewWebApp(new HttpClient(new BrokenServer(answer)) { BaseAddress = new Uri("http://localhost") });

        Assert.StartsWith(expected, await SignIn(app, "anna@example.com", "Correct-horse-1"));
    }

    private class BrokenServer(string? answer) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            answer is null
                ? throw new HttpRequestException()
                : Task.FromResult(new HttpResponseMessage(HttpStatusCode.BadGateway) { Content = new StringContent(answer) });
    }
}
