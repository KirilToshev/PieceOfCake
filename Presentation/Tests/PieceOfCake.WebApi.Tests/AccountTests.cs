using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication.BearerToken;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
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
        return email;
    }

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
