using System.Net;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.DependencyInjection;

namespace PieceOfCake.WebApi.Tests;

/// <summary>
/// The app gets the address of the visitor in the same way as in Azure, which adds it at the end of X-Forwarded-For.
/// Each test starts its own app, so the counts start at zero.
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class RateLimitTests(ApiFixture api) : IDisposable
{
    private readonly WebApplicationFactory<Program> _app =
        api.WithWebHostBuilder(builder => builder.UseSetting("FORWARDEDHEADERS_ENABLED", "true"));

    public void Dispose() => _app.Dispose();

    private async Task<HttpResponseMessage> Post(string url, string address, object? body = null, HttpClient? client = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = JsonContent.Create(body ?? NewCredentials()) };
        request.Headers.Add("X-Forwarded-For", address);
        return await (client ?? _app.CreateClient()).SendAsync(request);
    }

    private static object NewCredentials() => new { email = $"{Guid.NewGuid():N}@example.com", password = "Correct-horse-1" };

    private async Task UseUp(int times, HttpStatusCode expected, string url, string address, HttpClient? client = null)
    {
        for (var i = 0; i < times; i++)
            Assert.Equal(expected, (await Post(url, address, client: client)).StatusCode);
    }

    [Theory]
    [InlineData("en-US", "Too many tries.")]
    [InlineData("bg-BG", "Твърде много опити.")]
    public async Task Guessing_Should_Stop_After_20_Tries(string language, string expected)
    {
        await UseUp(20, HttpStatusCode.Unauthorized, "/api/account/login", "192.0.2.1");

        var client = _app.CreateClient();
        client.DefaultRequestHeaders.Add("Accept-Language", language);
        var refused = await Post("/api/account/login", "192.0.2.1", client: client);

        Assert.Equal(HttpStatusCode.TooManyRequests, refused.StatusCode);
        Assert.InRange(refused.Headers.RetryAfter!.Delta!.Value.TotalSeconds, 1, 300);
        Assert.StartsWith(expected, (await refused.Content.ReadFromJsonAsync<ProblemDetails>())!.Detail);

        // Codes count together with passwords. Someone else isn't affected.
        Assert.Equal(HttpStatusCode.TooManyRequests, (await Post("/api/account/confirm-email", "192.0.2.1")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Post("/api/account/login", "192.0.2.2")).StatusCode);
    }

    [Fact]
    public async Task Pretending_To_Have_Another_Address_Should_Not_Help()
    {
        for (var i = 0; i < 20; i++)
            await Post("/api/account/login", $"198.51.100.{i}, 192.0.2.1");

        Assert.Equal(HttpStatusCode.TooManyRequests, (await Post("/api/account/login", "198.51.100.99, 192.0.2.1")).StatusCode);
    }

    [Fact]
    public async Task All_Addresses_Of_One_IPv6_Connection_Should_Count_Together()
    {
        for (var i = 0; i < 20; i++)
            await Post("/api/account/login", $"2001:db8:1:2::{i:x}");

        Assert.Equal(HttpStatusCode.TooManyRequests, (await Post("/api/account/login", "2001:db8:1:2:ffff::1")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Post("/api/account/login", "2001:db8:1:3::1")).StatusCode);
    }

    [Fact]
    public async Task Emails_Should_Stop_After_10()
    {
        await UseUp(9, HttpStatusCode.NoContent, "/api/account/forgot-password", "192.0.2.1");
        await UseUp(1, HttpStatusCode.NoContent, "/api/account/register", "192.0.2.1");

        foreach (var action in new[] { "register", "forgot-password", "resend-confirmation" })
            Assert.Equal(HttpStatusCode.TooManyRequests, (await Post($"/api/account/{action}", "192.0.2.1")).StatusCode);

        // Who has an account already can still sign in.
        Assert.Equal(HttpStatusCode.Unauthorized, (await Post("/api/account/login", "192.0.2.1")).StatusCode);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task One_Person_Should_Get_5_Codes_Wherever_They_Are_Asked_From(bool hasAccount)
    {
        var email = $"{Guid.NewGuid():N}@example.com";
        if (hasAccount)
            await api.RegisterAndLogin(email);

        for (var i = 0; i < 5; i++)
        {
            var action = i % 2 == 0 ? "forgot-password" : "resend-confirmation";
            Assert.Equal(HttpStatusCode.NoContent, (await Post($"/api/account/{action}", $"192.0.2.{i}", new { email })).StatusCode);
        }

        // The answer is the same with and without an account.
        var refused = await Post("/api/account/forgot-password", "192.0.2.99", new { email = email.ToUpperInvariant() });
        Assert.Equal(HttpStatusCode.TooManyRequests, refused.StatusCode);
        Assert.InRange(refused.Headers.RetryAfter!.Delta!.Value.TotalSeconds, 1, 3600);
        Assert.StartsWith("Too many tries.", (await refused.Content.ReadFromJsonAsync<ProblemDetails>())!.Detail);

        // Someone else isn't affected.
        Assert.Equal(HttpStatusCode.NoContent, (await Post("/api/account/forgot-password", "192.0.2.99")).StatusCode);
    }

    private async Task<HttpClient> NewSignedInClient()
    {
        var client = _app.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", (await api.RegisterAndLogin($"{Guid.NewGuid():N}@example.com")).AccessToken);
        return client;
    }

    [Fact]
    public async Task Finding_People_Should_Stop_After_30_For_Each_User()
    {
        var url = $"/api/menus/{Guid.NewGuid()}/people";
        HttpClient[] clients = [await NewSignedInClient(), await NewSignedInClient()];

        // From another address each time.
        for (var i = 0; i < 30; i++)
            Assert.Equal(HttpStatusCode.NotFound, (await Post(url, $"192.0.2.{i}", new { name = "Maria" }, clients[0])).StatusCode);

        Assert.Equal(HttpStatusCode.TooManyRequests, (await Post(url, "192.0.2.99", new { name = "Maria" }, clients[0])).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Post(url, "192.0.2.99", new { name = "Maria" }, clients[1])).StatusCode);
    }

    /// <summary>
    /// Think twice before adding an endpoint to this list. A token to refresh is too long to guess, and the others only show public things.
    /// </summary>
    [Fact]
    public void Only_These_Open_Endpoints_Should_Have_No_Limit() =>
        Assert.Equal(
            ["/api/account/refresh", "/health", "/openapi/{documentName}.json"],
            api.Services.GetApiEndpoints()
                .Where(x => x.IsOpen() && x.Metadata.GetMetadata<EnableRateLimitingAttribute>() is null)
                .Select(x => $"/{x.RoutePattern.RawText!.TrimStart('/')}").Order(StringComparer.Ordinal));

    [Fact]
    public async Task Uploads_Should_Stop_After_60_For_One_User()
    {
        var (user, someoneElse) = (await NewSignedInClient(), await NewSignedInClient());
        await UseUp(60, HttpStatusCode.BadRequest, "/api/pictures", "192.0.2.1", user);

        Assert.Equal(HttpStatusCode.TooManyRequests, (await Post("/api/pictures", "192.0.2.2", client: user)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Post("/api/pictures", "192.0.2.1", client: someoneElse)).StatusCode);
    }
}
