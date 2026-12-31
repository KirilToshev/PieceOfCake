using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Routing;
using PieceOfCake.DAL.Identity;

namespace PieceOfCake.WebApi.Tests;

/// <summary>
/// Finds the endpoints in the app itself, so new ones are tested too.
/// </summary>
[Collection(ApiCollection.Name)]
public class LockedEndpointsTests(ApiFixture api)
{
    private readonly ILookup<bool, RouteEndpoint> _endpointsByOpen = api.Services.GetApiEndpoints().ToLookup(x => x.IsOpen());

    /// <summary>
    /// Everyone can call these. Think twice before adding one to the list.
    /// </summary>
    [Fact]
    public void Only_These_Endpoints_Should_Be_Open () =>
        Assert.Equal(
            [
                "/api/account/confirm-email", "/api/account/forgot-password", "/api/account/login", "/api/account/refresh",
                "/api/account/register", "/api/account/resend-confirmation", "/api/account/reset-password",
                "/health", "/openapi/{documentName}.json"
            ],
            _endpointsByOpen[true].Select(x => $"/{x.RoutePattern.RawText!.TrimStart('/')}").Order(StringComparer.Ordinal));

    [Fact]
    public async Task Other_Endpoints_Should_Need_A_Login ()
    {
        var expected = _endpointsByOpen[false].Select(Describe).Order(StringComparer.Ordinal);

        Assert.NotEmpty(expected);
        Assert.Equal(expected, await FindRefused(api.CreateClient(), HttpStatusCode.Unauthorized));
    }

    private static readonly string[] _forReviewers =
        ["GET /api/dishes/awaiting-approval", "POST /api/dishes/{id:guid}/approve", "POST /api/dishes/{id:guid}/reject"];

    [Theory]
    [InlineData(ApiFixture.NoClaims)]
    [InlineData(Claims.CanReview)]
    // Without the role, it allows nothing.
    [InlineData(Claims.CanManageAdmin)]
    public async Task These_Endpoints_Should_Need_A_Claim_Or_Role (string access) =>
        Assert.Equal(
            new[]
            {
                "DELETE /api/claims/{claim}/users/{userId:guid}",
                "DELETE /api/meal-of-the-day-types/{id:guid}", "DELETE /api/measure-units/{id:guid}",
                "DELETE /api/roles/{role}/users/{userId:guid}",
                "GET /api/claims/{claim}/users", "GET /api/roles/{role}/users", "GET /api/users",
                "POST /api/claims/{claim}/users",
                "POST /api/meal-of-the-day-types", "POST /api/measure-units",
                "POST /api/roles/{role}/users",
                "PUT /api/meal-of-the-day-types/{id:guid}", "PUT /api/meal-of-the-day-types/{id:guid}/position",
                "PUT /api/measure-units/{id:guid}"
            }.Concat(access == Claims.CanReview ? [] : _forReviewers).Order(StringComparer.Ordinal),
            await FindRefused(api.CreateSignedInClient(access), HttpStatusCode.Forbidden));

    [Fact]
    public async Task Editors_Should_Not_Use_These_Endpoints () =>
        Assert.Equal(
            new[]
            {
                "DELETE /api/claims/{claim}/users/{userId:guid}", "DELETE /api/roles/{role}/users/{userId:guid}",
                "GET /api/claims/{claim}/users", "GET /api/roles/{role}/users", "GET /api/users",
                "POST /api/claims/{claim}/users", "POST /api/roles/{role}/users"
            }.Concat(_forReviewers).Order(StringComparer.Ordinal),
            await FindRefused(api.CreateSignedInClient(Claims.CanEdit), HttpStatusCode.Forbidden));

    [Fact]
    public async Task Not_Every_Administrator_Should_Take_Away_Roles () =>
        Assert.Equal(
            ["DELETE /api/roles/{role}/users/{userId:guid}"],
            await FindRefused(api.CreateSignedInClient(Roles.Admin), HttpStatusCode.Forbidden));

    [Fact]
    public async Task First_Administrator_Should_Use_All_Endpoints ()
    {
        var client = api.CreateSignedInClient(ApiFixture.FirstAdmin);

        Assert.Empty(await FindRefused(client, HttpStatusCode.Forbidden));
        Assert.Empty(await FindRefused(client, HttpStatusCode.Unauthorized));
    }

    private static string Method (RouteEndpoint endpoint) =>
        endpoint.Metadata.GetRequiredMetadata<IHttpMethodMetadata>().HttpMethods.Single();

    private static string Describe (RouteEndpoint endpoint) => $"{Method(endpoint)} /{endpoint.RoutePattern.RawText}";

    /// <summary>
    /// Calls every locked endpoint with an unknown id and an empty body, so nothing really changes.
    /// </summary>
    private async Task<IEnumerable<string>> FindRefused (HttpClient client, HttpStatusCode refusal)
    {
        var refused = new List<string>();
        foreach (var endpoint in _endpointsByOpen[false])
        {
            var url = endpoint.RoutePattern.RawText!.Replace("{role}", Roles.Admin).Replace("{claim}", Claims.CanEdit);
            url = Regex.Replace(url, @"\{\w+:guid\}", Guid.NewGuid().ToString()).Replace("{place:int}", "1");
            using var request = new HttpRequestMessage(new HttpMethod(Method(endpoint)), url);
            if (request.Method != HttpMethod.Get)
                request.Content = JsonContent.Create(new { });
            if ((await client.SendAsync(request)).StatusCode == refusal)
                refused.Add(Describe(endpoint));
        }

        return refused.Order(StringComparer.Ordinal);
    }
}
