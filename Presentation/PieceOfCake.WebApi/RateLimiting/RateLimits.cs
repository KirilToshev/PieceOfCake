namespace PieceOfCake.WebApi.RateLimiting;

/// <summary>
/// The actions that nobody may do too often. Endpoints name one of these with [EnableRateLimiting],
/// and all endpoints with the same name count together.
/// How often is in <see cref="ServiceCollectionExtensions.AddRateLimits"/>.
/// </summary>
public static class RateLimits
{
    /// <summary>
    /// Trying a password or a code from an email.
    /// </summary>
    public const string Guessing = nameof(Guessing);

    /// <summary>
    /// Anything that sends an email.
    /// </summary>
    public const string Emails = nameof(Emails);

    /// <summary>
    /// Adding someone by email address, because the answer tells whether they have an account.
    /// </summary>
    public const string FindingPeople = nameof(FindingPeople);

    /// <summary>
    /// Uploading a picture, because shrinking it is a lot of work for our small server.
    /// </summary>
    public const string Uploading = nameof(Uploading);
}
