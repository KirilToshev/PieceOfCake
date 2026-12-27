using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using PieceOfCake.DAL.Identity;

namespace PieceOfCake.WebApi.Accounts;

/// <summary>
/// The codes of 6 digits that we email to people, to confirm their address or to choose a new password.
/// </summary>
/// <remarks>
/// ASP.NET Core Identity has such codes too, but those can be guessed without a limit, even when nobody asked for one.
/// Ours only exist after asking, and stop working after a few tries. A new code replaces the previous one.
/// </remarks>
public class EmailCodeProvider(IOptions<EmailCodeOptions> options) : IUserTwoFactorTokenProvider<User>
{
    public const string Name = "EmailCode";

    private const int MaxTries = 5;

    private record StoredCode (string Hash, DateTimeOffset ExpiresAt, int TriesLeft);

    public async Task<string> GenerateAsync (string purpose, UserManager<User> manager, User user)
    {
        var code = RandomNumberGenerator.GetInt32(1_000_000).ToString("D6", CultureInfo.InvariantCulture);
        var hash = manager.PasswordHasher.HashPassword(user, WithStamp(code, user));

        var result = await StoreAsync(new(hash, DateTimeOffset.UtcNow + options.Value.Lifespan, MaxTries), purpose, manager, user);
        return result.Succeeded ? code : throw new InvalidOperationException($"The code can't be stored. {result.ErrorText()}");
    }

    public async Task<bool> ValidateAsync (string purpose, string token, UserManager<User> manager, User user)
    {
        if (string.IsNullOrEmpty(token)
            || await manager.GetAuthenticationTokenAsync(user, Name, purpose) is not { } json
            || JsonSerializer.Deserialize<StoredCode>(json) is not { TriesLeft: > 0 } stored
            || stored.ExpiresAt <= DateTimeOffset.UtcNow)
            return false;

        // Counts the try before looking at the code. When many arrive at once, only one of them can be stored.
        // The others stop here, so nobody gets extra tries that way.
        if (!(await StoreAsync(stored with { TriesLeft = stored.TriesLeft - 1 }, purpose, manager, user)).Succeeded)
            return false;

        return manager.PasswordHasher.VerifyHashedPassword(user, stored.Hash, WithStamp(token, user)) != PasswordVerificationResult.Failed;
    }

    /// <summary>
    /// No, because these codes are not for signing in.
    /// </summary>
    public Task<bool> CanGenerateTwoFactorTokenAsync (UserManager<User> manager, User user) => Task.FromResult(false);

    private static Task<IdentityResult> StoreAsync (StoredCode code, string purpose, UserManager<User> manager, User user) =>
        manager.SetAuthenticationTokenAsync(user, Name, purpose, JsonSerializer.Serialize(code));

    /// <summary>
    /// The stamp changes with the password, so a code can't be used for a second new password.
    /// </summary>
    private static string WithStamp (string code, User user) => code + user.SecurityStamp;
}
