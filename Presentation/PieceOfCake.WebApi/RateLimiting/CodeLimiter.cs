using System.Threading.RateLimiting;

namespace PieceOfCake.WebApi.RateLimiting;

/// <summary>
/// Limits how many codes one person gets by email, wherever the requests come from. Every new code gives a few more
/// tries to guess it, and someone with many internet addresses doesn't reach the limit of <see cref="RateLimits.Emails"/>.
/// </summary>
public sealed class CodeLimiter : IDisposable
{
    private readonly PartitionedRateLimiter<string> _limiter =
        PartitionedRateLimiter.Create<string, string>(person => ServiceCollectionExtensions.Limit(person, 5, TimeSpan.FromHours(1)));

    public RateLimitLease Ask (string person) => _limiter.AttemptAcquire(person);

    public void Dispose () => _limiter.Dispose();
}
