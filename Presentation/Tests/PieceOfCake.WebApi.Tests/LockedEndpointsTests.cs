using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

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
            ["/api/account/login", "/api/account/refresh", "/api/account/register", "/health", "/openapi/{documentName}.json"],
            _endpointsByOpen[true].Select(x => $"/{x.RoutePattern.RawText!.TrimStart('/')}").Order(StringComparer.Ordinal));

    [Fact]
    public async Task Other_Endpoints_Should_Need_A_Login ()
    {
        var client = api.CreateClient();
        var answers = new List<(string Endpoint, HttpStatusCode Answer)>();
        foreach (var endpoint in _endpointsByOpen[false])
        {
            var method = endpoint.Metadata.GetRequiredMetadata<IHttpMethodMetadata>().HttpMethods.Single();
            var url = Regex.Replace(endpoint.RoutePattern.RawText!, @"\{id\b.*?\}", Guid.NewGuid().ToString());
            using var request = new HttpRequestMessage(new HttpMethod(method), url);
            answers.Add(($"{method} {url}", (await client.SendAsync(request)).StatusCode));
        }

        Assert.NotEmpty(answers);
        Assert.Empty(answers.Where(x => x.Answer != HttpStatusCode.Unauthorized));
    }
}
