using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication.BearerToken;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PieceOfCake.Contracts.AccountFeature;
using PieceOfCake.Contracts.Common;
using PieceOfCake.DAL;
using PieceOfCake.DAL.Identity;
using PieceOfCake.WebApi.Accounts;

namespace PieceOfCake.WebApi.Tests;

[Collection(ApiCollection.Name)]
public class AccountTests(ApiFixture api)
{
    private const string Password = "Correct-horse-1";
    private const string AccountUrl = "/api/account";

    // Keeps cookies, like a browser.
    private readonly HttpClient _client = api.CreateClient();

    private static string NewEmail () => $"{Guid.NewGuid():N}@example.com";

    private Task<HttpResponseMessage> Register (string email, string password = Password) =>
        _client.PostAsJsonAsync("/api/account/register", new { email, password });

    private Task<HttpResponseMessage> Login (string email, string password = Password, string query = "") =>
        _client.PostAsJsonAsync($"/api/account/login{query}", new { email, password });

    private async Task<string> RegisterNewUser ()
    {
        var email = NewEmail();
        Assert.Equal(HttpStatusCode.NoContent, (await Register(email)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await Confirm(email, await ReadCode(email))).StatusCode);
        return email;
    }

    private async Task<string> ReadCode (string email) => (await api.GetEmails(email))[0].Code;

    private static string OtherThan (string code) => code == "000000" ? "111111" : "000000";

    private Task<HttpResponseMessage> Confirm (string email, string code) =>
        _client.PostAsJsonAsync("/api/account/confirm-email", new { email, code });

    private Task<HttpResponseMessage> ResendConfirmation (string email) =>
        _client.PostAsJsonAsync("/api/account/resend-confirmation", new { email });

    private Task<HttpResponseMessage> ForgotPassword (string email) =>
        _client.PostAsJsonAsync("/api/account/forgot-password", new { email });

    private Task<HttpResponseMessage> ResetPassword (string email, string code, string newPassword = "Another-password-2") =>
        _client.PostAsJsonAsync("/api/account/reset-password", new { email, code, newPassword });

    private static async Task<AccessTokenResponse> ReadToken (HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<AccessTokenResponse>())!;
    }

    private Task<HttpResponseMessage> Refresh (string refreshToken) =>
        _client.PostAsJsonAsync("/api/account/refresh", new { refreshToken });

    private static async Task<HttpResponseMessage> GetAccount (HttpClient client, string token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, AccountUrl);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await client.SendAsync(request);
    }

    private static async Task<string> ReadError (HttpResponseMessage response, HttpStatusCode expected)
    {
        Assert.Equal(expected, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ProblemDetails>())!.Detail!;
    }

    [Fact]
    public async Task Account_Should_Only_Sign_In_After_Confirming_The_Address ()
    {
        var email = NewEmail();
        await Register(email);

        // Only someone who knows the password hears that the account exists.
        Assert.Contains("password is wrong", await ReadError(await Login(email, "wrong password"), HttpStatusCode.Unauthorized));
        Assert.Contains("Confirm your email address first", await ReadError(await Login(email), HttpStatusCode.Forbidden));

        var code = await ReadCode(email);
        Assert.Contains("code is wrong", await ReadError(await Confirm(email, OtherThan(code)), HttpStatusCode.BadRequest));
        Assert.Contains("code is wrong", await ReadError(await Confirm(NewEmail(), code), HttpStatusCode.BadRequest));
        Assert.Equal(HttpStatusCode.Forbidden, (await Login(email)).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await Confirm(email, code)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Login(email)).StatusCode);
    }

    [Fact]
    public async Task Address_Should_Be_Confirmed_With_The_Newest_Code ()
    {
        var email = NewEmail();
        await Register(email);
        var first = await ReadCode(email);
        Assert.Equal(HttpStatusCode.NoContent, (await ResendConfirmation(email)).StatusCode);
        var second = await ReadCode(email);

        // Once in a million times, both codes are the same.
        if (first != second)
            Assert.Equal(HttpStatusCode.BadRequest, (await Confirm(email, first)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await Confirm(email, second)).StatusCode);

        // Nobody else gets an email, but the answer doesn't tell.
        var unknown = NewEmail();
        foreach (var address in new[] { email, unknown })
            Assert.Equal(HttpStatusCode.NoContent, (await ResendConfirmation(address)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await ForgotPassword(unknown)).StatusCode);
        Assert.Equal(2, (await api.GetEmails(email)).Count);
        Assert.Empty(await api.GetEmails(unknown));
    }

    [Theory]
    [InlineData("en-US", "Confirm your email address", "Welcome to PieceOfCake!", "Choose a new password")]
    [InlineData("bg", "Потвърдете имейл адреса си", "Добре дошли в PieceOfCake!", "Изберете нова парола")]
    public async Task Emails_Should_Be_In_The_Language_Of_The_Request (string language, string subject, string text, string resetSubject)
    {
        var email = NewEmail();
        _client.DefaultRequestHeaders.Add("Accept-Language", language);

        await Register(email);
        var confirmation = Assert.Single(await api.GetEmails(email));
        Assert.Equal(subject, confirmation.Subject);
        Assert.Contains(text, confirmation.Text);
        Assert.Contains("15 ", confirmation.Text);

        await ForgotPassword(email);
        Assert.Equal(resetSubject, (await api.GetEmails(email))[0].Subject);
    }

    [Fact]
    public async Task Forgotten_Password_Should_Be_Replaced_With_A_Code ()
    {
        const string newPassword = "Another-password-2";
        var email = await RegisterNewUser();
        var token = await ReadToken(await Login(email));
        for (var i = 0; i < 5; i++)
            await Login(email, "wrong password");
        Assert.Contains("Too many wrong passwords", await ReadError(await Login(email), HttpStatusCode.Unauthorized));

        Assert.Equal(HttpStatusCode.NoContent, (await ForgotPassword(email)).StatusCode);
        var code = await ReadCode(email);
        Assert.Contains("code is wrong", await ReadError(await ResetPassword(email, OtherThan(code)), HttpStatusCode.BadRequest));
        Assert.Contains("code is wrong", await ReadError(await ResetPassword(NewEmail(), code), HttpStatusCode.BadRequest));
        // A weak password doesn't use up the code.
        Assert.Contains("at least 6 characters", await ReadError(await ResetPassword(email, code, "Ab1!x"), HttpStatusCode.BadRequest));
        Assert.Equal(HttpStatusCode.NoContent, (await ResetPassword(email, code, newPassword)).StatusCode);

        // The new password works at once, also after too many wrong ones. Other devices have to sign in again.
        Assert.Equal(HttpStatusCode.OK, (await Login(email, newPassword)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Login(email)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Refresh(token.RefreshToken)).StatusCode);
        Assert.Contains("code is wrong", await ReadError(await ResetPassword(email, code), HttpStatusCode.BadRequest));
    }

    [Fact]
    public async Task Real_Owner_Should_Take_Over_An_Account_That_Someone_Else_Registered ()
    {
        var email = NewEmail();
        await Register(email, "Of-a-stranger-1");
        var confirmationCode = await ReadCode(email);

        await ForgotPassword(email);
        Assert.Equal(HttpStatusCode.BadRequest, (await ResetPassword(email, confirmationCode)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await ResetPassword(email, await ReadCode(email), Password)).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await Login(email)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Login(email, "Of-a-stranger-1")).StatusCode);
    }

    [Fact]
    public async Task Code_Should_Stop_Working_After_Five_Tries ()
    {
        var email = NewEmail();
        await Register(email);
        var code = await ReadCode(email);
        for (var i = 0; i < 5; i++)
            Assert.Equal(HttpStatusCode.BadRequest, (await Confirm(email, OtherThan(code))).StatusCode);

        Assert.Equal(HttpStatusCode.BadRequest, (await Confirm(email, code)).StatusCode);

        await ResendConfirmation(email);
        Assert.Equal(HttpStatusCode.NoContent, (await Confirm(email, await ReadCode(email))).StatusCode);
    }

    /// <summary>
    /// Otherwise someone could send thousands of codes at once, before the first one is counted.
    /// </summary>
    [Fact]
    public async Task Tries_At_The_Same_Moment_Should_Not_Give_Extra_Ones ()
    {
        var email = NewEmail();
        await Register(email);
        var code = await ReadCode(email);
        await using var scope1 = api.Services.CreateAsyncScope();
        await using var scope2 = api.Services.CreateAsyncScope();
        var users1 = scope1.ServiceProvider.GetRequiredService<UserManager<User>>();
        var users2 = scope2.ServiceProvider.GetRequiredService<UserManager<User>>();
        var user1 = (await users1.FindByEmailAsync(email))!;
        var user2 = (await users2.FindByEmailAsync(email))!;

        Assert.False((await users1.ConfirmEmailAsync(user1, OtherThan(code))).Succeeded);
        // The right code, but this request started before the first one was counted.
        Assert.False((await users2.ConfirmEmailAsync(user2, code)).Succeeded);

        Assert.Equal(HttpStatusCode.NoContent, (await Confirm(email, code)).StatusCode);
    }

    [Fact]
    public async Task Expired_Code_Should_Be_Refused ()
    {
        await using var app = api.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.Configure<EmailCodeOptions>(options => options.Lifespan = TimeSpan.Zero)));
        var email = NewEmail();
        await app.CreateClient().PostAsJsonAsync("/api/account/register", new { email, password = Password });

        Assert.Equal(HttpStatusCode.BadRequest, (await Confirm(email, await ReadCode(email))).StatusCode);
    }

    [Fact]
    public async Task Account_Should_Be_Created_When_The_Mail_Server_Is_Down ()
    {
        await using var app = api.WithWebHostBuilder(builder => builder.UseSetting("Email:Port", "1"));
        var email = NewEmail();

        var response = await app.CreateClient().PostAsJsonAsync("/api/account/register", new { email, password = Password });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Empty(await api.GetEmails(email));
        await ResendConfirmation(email);
        Assert.Equal(HttpStatusCode.NoContent, (await Confirm(email, await ReadCode(email))).StatusCode);
    }

    [Theory]
    [InlineData("confirm-email", HttpStatusCode.BadRequest)]
    [InlineData("reset-password", HttpStatusCode.BadRequest)]
    [InlineData("resend-confirmation", HttpStatusCode.NoContent)]
    [InlineData("forgot-password", HttpStatusCode.NoContent)]
    [InlineData("login", HttpStatusCode.Unauthorized)]
    public async Task Empty_Request_Should_Not_Be_An_Error_500 (string action, HttpStatusCode expected) =>
        Assert.Equal(expected, (await _client.PostAsJsonAsync($"/api/account/{action}", new { })).StatusCode);

    [Fact]
    public async Task Cookie_Should_Work_Until_Logout ()
    {
        var email = await RegisterNewUser();
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.GetAsync(AccountUrl)).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await Login(email, query: "?useCookies=true")).StatusCode);
        Assert.Equal(email, (await _client.GetFromJsonAsync<AccountGetDto>(AccountUrl))!.Email);

        Assert.Equal(HttpStatusCode.NoContent, (await _client.PostAsync("/api/account/logout", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.GetAsync(AccountUrl)).StatusCode);
    }

    [Fact]
    public async Task Display_Name_Should_Be_Checked_And_Saved ()
    {
        const string nameUrl = $"{AccountUrl}/display-name";
        const string registerUrl = $"{AccountUrl}/register";
        var email = NewEmail();
        var wrongNames = new[]
        {
            ("boss@example.com", "A name can't contain @, because others could take it for an email address."),
            (new string('a', 51), "Person name can't be longer than 50 characters.")
        };
        foreach (var (displayName, error) in wrongNames)
        {
            var refused = await _client.PostAsJsonAsync(registerUrl, new { email, password = Password, displayName });
            Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
            Assert.Equal(error, (await refused.Content.ReadFromJsonAsync<ProblemDetails>())!.Detail);
        }

        // The account doesn't exist yet, so nothing was saved.
        var registered = await _client.PostAsJsonAsync(registerUrl, new { email, password = Password, displayName = " Мария " });
        Assert.Equal(HttpStatusCode.NoContent, registered.StatusCode);
        await Confirm(email, await ReadCode(email));
        await Login(email, query: "?useCookies=true");
        async Task<string?> ReadName () => (await _client.GetFromJsonAsync<AccountGetDto>(AccountUrl))!.DisplayName;
        Assert.Equal("Мария", await ReadName());

        foreach (var (displayName, _) in wrongNames)
            Assert.Equal(HttpStatusCode.BadRequest, (await _client.PutAsJsonAsync(nameUrl, new { displayName })).StatusCode);
        Assert.Equal("Мария", await ReadName());

        foreach (var (displayName, expected) in new[] { ("Maria B.", "Maria B."), (" ", null), ("Maria", "Maria"), (null, null) })
        {
            Assert.Equal(HttpStatusCode.NoContent, (await _client.PutAsJsonAsync(nameUrl, new { displayName })).StatusCode);
            Assert.Equal(expected, await ReadName());
        }
    }

    [Fact]
    public async Task Settings_Should_Be_Saved_With_The_Account ()
    {
        const string settingsUrl = $"{AccountUrl}/settings";
        await Login(await RegisterNewUser(), query: "?useCookies=true");
        async Task<string?> ReadLanguage () => (await _client.GetFromJsonAsync<AccountGetDto>(AccountUrl))!.Settings.Language;
        Assert.Null(await ReadLanguage());

        foreach (var language in Languages.All)
        {
            Assert.Equal(HttpStatusCode.NoContent, (await _client.PutAsJsonAsync(settingsUrl, new { language })).StatusCode);
            Assert.Equal(language, await ReadLanguage());
        }

        foreach (var language in new[] { "fr", "BG", "" })
            Assert.Equal(HttpStatusCode.BadRequest, (await _client.PutAsJsonAsync(settingsUrl, new { language })).StatusCode);
        Assert.Equal(Languages.All[^1], await ReadLanguage());

        Assert.Equal(HttpStatusCode.NoContent, (await _client.PutAsJsonAsync(settingsUrl, new { language = (string?)null })).StatusCode);
        Assert.Null(await ReadLanguage());
    }

    [Fact]
    public async Task Token_Should_Work_And_Be_Refreshed ()
    {
        var email = await RegisterNewUser();
        var token = await ReadToken(await Login(email));
        Assert.Equal(HttpStatusCode.OK, (await GetAccount(_client, token.AccessToken)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await GetAccount(_client, "something else")).StatusCode);

        var refreshed = await ReadToken(await Refresh(token.RefreshToken));

        Assert.NotEqual(token.AccessToken, refreshed.AccessToken);
        Assert.Equal(HttpStatusCode.OK, (await GetAccount(_client, refreshed.AccessToken)).StatusCode);
    }

    [Fact]
    public async Task Refresh_Should_Refuse_Other_Tokens_And_Stop_After_A_New_Password ()
    {
        var email = await RegisterNewUser();
        var token = await ReadToken(await Login(email));
        Assert.Equal(HttpStatusCode.Unauthorized, (await Refresh("something else")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Refresh(token.AccessToken)).StatusCode);

        await Login(email, query: "?useCookies=true");
        await _client.PutAsJsonAsync("/api/account/password", new { currentPassword = Password, newPassword = "Another-password-2" });

        Assert.Equal(HttpStatusCode.Unauthorized, (await Refresh(token.RefreshToken)).StatusCode);
    }

    [Fact]
    public async Task Refresh_Should_Refuse_An_Expired_Token ()
    {
        await using var app = api.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.Configure<BearerTokenOptions>(IdentityConstants.BearerScheme, options => options.RefreshTokenExpiration = TimeSpan.Zero)));
        var email = await RegisterNewUser();
        var token = await ReadToken(await app.CreateClient().PostAsJsonAsync("/api/account/login", new { email, password = Password }));

        Assert.Equal(HttpStatusCode.Unauthorized, (await Refresh(token.RefreshToken)).StatusCode);
    }

    [Fact]
    public async Task Token_Should_Still_Work_After_A_Restart ()
    {
        var token = await ReadToken(await Login(await RegisterNewUser()));

        // A second app with the same database, as if Azure had started it again.
        await using var restarted = api.WithWebHostBuilder(_ => { });

        Assert.Equal(HttpStatusCode.OK, (await GetAccount(restarted.CreateClient(), token.AccessToken)).StatusCode);
        await using var scope = api.Services.CreateAsyncScope();
        Assert.True(await scope.ServiceProvider.GetRequiredService<PocDbContext>().DataProtectionKeys.AnyAsync());
    }

    [Theory]
    [InlineData("/api/account", "get", true)]
    [InlineData("/api/products", "get", true)]
    [InlineData("/api/account/login", "post", false)]
    public async Task Swagger_Should_Show_Which_Endpoints_Need_A_Login (string url, string method, bool expected)
    {
        var document = await _client.GetFromJsonAsync<JsonElement>("/openapi/v1.json");

        var scheme = Assert.Single(document.GetProperty("components").GetProperty("securitySchemes").EnumerateObject());
        Assert.Equal("bearer", scheme.Value.GetProperty("scheme").GetString());
        var endpoint = document.GetProperty("paths").GetProperty(url).GetProperty(method);
        Assert.Equal(expected, endpoint.TryGetProperty("security", out var security));
        if (expected)
            Assert.True(Assert.Single(security.EnumerateArray()).TryGetProperty(scheme.Name, out _));
    }

    [Theory]
    [InlineData("en-US", "There is already an account with the email address")]
    [InlineData("bg-BG", "Вече има профил с имейл адрес")]
    public async Task Second_Account_With_The_Same_Email_Should_Be_Refused (string language, string expected)
    {
        var email = await RegisterNewUser();
        _client.DefaultRequestHeaders.Add("Accept-Language", language);

        Assert.Contains(expected, await ReadError(await Register(email.ToUpperInvariant()), HttpStatusCode.BadRequest));
    }

    [Theory]
    [InlineData("not an email", Password, "is not a valid email address")]
    [InlineData("o'neil@example.com", Password, "is not a valid email address")]
    [InlineData("weak@example.com", "Ab1!x", "at least 6 characters")]
    [InlineData("weak@example.com", "Password!", "one digit")]
    [InlineData("weak@example.com", "PASSWORD1!", "one small letter")]
    [InlineData("weak@example.com", "password1!", "one capital letter")]
    [InlineData("weak@example.com", "Password1", "one symbol")]
    public async Task Invalid_Account_Should_Be_Refused (string email, string password, string expected) =>
        Assert.Contains(expected, await ReadError(await Register(email, password), HttpStatusCode.BadRequest));

    [Fact]
    public async Task Password_Should_Only_Change_With_The_Current_One ()
    {
        const string newPassword = "Another-password-2";
        var email = await RegisterNewUser();
        await Login(email, query: "?useCookies=true");

        var refused = await _client.PutAsJsonAsync("/api/account/password", new { currentPassword = "something else", newPassword });
        Assert.Contains("current password is wrong", await ReadError(refused, HttpStatusCode.BadRequest));

        var changed = await _client.PutAsJsonAsync("/api/account/password", new { currentPassword = Password, newPassword });
        Assert.Equal(HttpStatusCode.NoContent, changed.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Login(email)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Login(email, newPassword)).StatusCode);
    }

    [Fact]
    public async Task Account_Should_Only_Be_Deleted_With_The_Password ()
    {
        const string url = "/api/account/delete";
        var email = await RegisterNewUser();
        var token = await ReadToken(await Login(email));
        await Login(email, query: "?useCookies=true");

        foreach (var body in new object[] { new { }, new { password = "" }, new { password = "something else" } })
            Assert.Contains("current password is wrong", await ReadError(await _client.PostAsJsonAsync(url, body), HttpStatusCode.BadRequest));
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync(AccountUrl)).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await _client.PostAsJsonAsync(url, new { password = Password })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.GetAsync(AccountUrl)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Login(email)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Refresh(token.RefreshToken)).StatusCode);

        // The address is free again.
        Assert.Equal(HttpStatusCode.NoContent, (await Register(email)).StatusCode);
    }

    [Fact]
    public async Task Administrators_Should_Not_Delete_Their_Account ()
    {
        var token = await api.RegisterAndLogin(NewEmail(), Roles.Admin);
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.AccessToken);

        var refused = await _client.PostAsJsonAsync("/api/account/delete", new { password = Password });

        Assert.Contains("take away your admin role first", await ReadError(refused, HttpStatusCode.BadRequest));
        Assert.Equal(HttpStatusCode.OK, (await Refresh(token.RefreshToken)).StatusCode);
    }

    [Fact]
    public async Task Account_Should_Be_Locked_After_Five_Wrong_Passwords ()
    {
        var email = await RegisterNewUser();
        for (var i = 0; i < 4; i++)
            Assert.Contains("password is wrong", await ReadError(await Login(email, "wrong password"), HttpStatusCode.Unauthorized));

        // The fifth one locks the account. Then the right password doesn't work either.
        foreach (var password in new[] { "wrong password", Password })
            Assert.Contains("Too many wrong passwords", await ReadError(await Login(email, password), HttpStatusCode.Unauthorized));
    }
}
