using Microsoft.AspNetCore.Routing.Patterns;

namespace PieceOfCake.WebApi.WebApp;

public static class WebApplicationExtensions
{
    /// <summary>
    /// Serves the web app: its files, and a page for each of its addresses. They are open to everyone, because they contain no data.
    /// The app in the browser asks people to sign in, and gets the data from the API.
    /// </summary>
    public static void MapWebApp(this WebApplication app)
    {
        // A group, because Blazor also adds files of its own. Calling AllowAnonymous on the pages leaves those locked.
        var webApp = app.MapGroup("").AllowAnonymous();
        webApp.MapStaticAssets();
        var pages = webApp.MapRazorComponents<App>()
            .AddInteractiveWebAssemblyRenderMode()
            .AddAdditionalAssemblies(typeof(Web.Routes).Assembly);

        // The page for unknown addresses. A wrong address of the API should still get an error, and not a page.
        pages.Add(endpoint =>
        {
            if (endpoint is RouteEndpointBuilder { RoutePattern.RawText: "/{*Path:nonfile}" } notFound)
                notFound.RoutePattern = RoutePatternFactory.Parse("/{*Path:nonfile:regex(^(?!api(/|$)))}");
        });
    }
}
