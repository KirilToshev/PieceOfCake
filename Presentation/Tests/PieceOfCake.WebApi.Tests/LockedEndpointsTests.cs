using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using PieceOfCake.DAL.Identity;

namespace PieceOfCake.WebApi.Tests;

/// <summary>
/// Finds the endpoints in the app itself, so new ones are tested too.
/// </summary>
[Collection(ApiCollection.Name)]
public class LockedEndpointsTests(ApiFixture api)
{
    private readonly ILookup<bool, RouteEndpoint> _endpointsByOpen = api.Services.GetRequiredService<EndpointDataSource>()
        .Endpoints.OfType<RouteEndpoint>().ToLookup(x => x.Metadata.GetMetadata<IAllowAnonymous>() is not null);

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

    [Theory]
    [InlineData(ApiFixture.NoRole)]
    [InlineData(Roles.Reviewer)]
    public async Task Only_Administrators_Should_Use_These_Endpoints (string role) =>
        Assert.Equal(
            [
                "DELETE /api/meal-of-the-day-types/{id:guid}", "DELETE /api/measure-units/{id:guid}", "DELETE /api/products/{id:guid}",
                "DELETE /api/roles/{role}/users/{userId:guid}",
                "GET /api/roles/{role}/users",
                "POST /api/meal-of-the-day-types", "POST /api/measure-units",
                "POST /api/roles/{role}/users",
                "PUT /api/meal-of-the-day-types/{id:guid}", "PUT /api/measure-units/{id:guid}", "PUT /api/products/{id:guid}"
            ],
            await FindRefused(api.CreateSignedInClient(role), HttpStatusCode.Forbidden));

    [Fact]
    public async Task Administrators_Should_Use_All_Endpoints ()
    {
        var client = api.CreateSignedInClient(Roles.Admin);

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
            var url = endpoint.RoutePattern.RawText!.Replace("{role}", Roles.Reviewer);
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
