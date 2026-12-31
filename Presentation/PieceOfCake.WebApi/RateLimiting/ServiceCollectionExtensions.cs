using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Security.Claims;
using System.Threading.RateLimiting;
using PieceOfCake.Core.Common.Resources;

namespace PieceOfCake.WebApi.RateLimiting;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Refuses with a 429 whoever does something too often. The counts are in memory, so they start again with the app.
    /// </summary>
    public static IServiceCollection AddRateLimits (this IServiceCollection services) => services.AddSingleton<CodeLimiter>().AddRateLimiter(options =>
    {
        // By address, because nobody is signed in yet. High enough for a family or an office that shares one.
        options.AddPolicy(RateLimits.Guessing, context => Limit(Address(context), 20, TimeSpan.FromMinutes(5)));
        options.AddPolicy(RateLimits.Emails, context => Limit(Address(context), 10, TimeSpan.FromHours(1)));
        options.AddPolicy(RateLimits.FindingPeople, context => Limit(User(context), 30, TimeSpan.FromHours(1)));
        options.AddPolicy(RateLimits.Uploading, context => Limit(User(context), 60, TimeSpan.FromHours(1)));

        options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
        options.OnRejected = async (rejected, _) =>
        {
            var context = rejected.HttpContext;
            context.Response.SetRetryAfter(rejected.Lease);
            await context.RequestServices.GetRequiredService<IProblemDetailsService>().WriteAsync(new()
            {
                HttpContext = context,
                ProblemDetails =
                {
                    Status = StatusCodes.Status429TooManyRequests,
                    Detail = context.RequestServices.GetRequiredService<IResources>().UserErrors.TooManyTries
                }
            });
        };
    });

    /// <summary>
    /// Tells the app how many seconds to wait.
    /// </summary>
    public static void SetRetryAfter (this HttpResponse response, RateLimitLease refused)
    {
        if (refused.TryGetMetadata(MetadataName.RetryAfter, out var wait))
            response.Headers.RetryAfter = Math.Ceiling(wait.TotalSeconds).ToString(CultureInfo.InvariantCulture);
    }

    // Counts in parts of the window. Otherwise someone could use up two windows around the moment when a new one starts.
    internal static RateLimitPartition<string> Limit (string who, int times, TimeSpan window) =>
        RateLimitPartition.GetSlidingWindowLimiter(who, _ => new() { PermitLimit = times, Window = window, SegmentsPerWindow = 5 });

    private static string User (HttpContext context) => context.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? Address(context);

    /// <summary>
    /// The internet address of the visitor. Azure passes it on, see ASPNETCORE_FORWARDEDHEADERS_ENABLED in infra/main/web-api.tf.
    /// </summary>
    private static string Address (HttpContext context)
    {
        if (context.Connection.RemoteIpAddress is not { } address)
            return "unknown";
        if (address.IsIPv4MappedToIPv6)
            address = address.MapToIPv4();

        // With IPv6, every connection gets at least 2^64 addresses. They only differ in the second half.
        return address.AddressFamily == AddressFamily.InterNetworkV6
            ? new IPAddress([.. address.GetAddressBytes()[..8], .. new byte[8]]).ToString()
            : address.ToString();
    }
}
