using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components.Endpoints;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.StaticAssets;
using Microsoft.Extensions.DependencyInjection;

namespace PieceOfCake.WebApi.Tests;

public static class EndpointExtensions
{
    /// <summary>
    /// All endpoints of the app, without the pages and files of the web app. Those are open to everyone, and contain no data.
    /// </summary>
    public static IEnumerable<RouteEndpoint> GetApiEndpoints(this IServiceProvider services) =>
        services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Where(x => x.Metadata.GetMetadata<ComponentTypeMetadata>() is null
                && x.Metadata.GetMetadata<StaticAssetDescriptor>() is null
                && !x.RoutePattern.RawText!.TrimStart('/').StartsWith("_framework/")
                // Only while developing: finds files that were added after the build.
                && x.RoutePattern.RawText != "/{**path:file}");

    public static bool IsOpen(this RouteEndpoint endpoint) => endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null;
}
