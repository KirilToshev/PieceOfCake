using System.Security.Cryptography;
using System.Text;

namespace PieceOfCake.Core.MenuFeature.ValueObjects;

/// <summary>
/// Lets someone with an account take a place in a menu, with a link that works once.
/// </summary>
public record MenuInvitation
{
    public static readonly TimeSpan Lifespan = TimeSpan.FromDays(7);

    private MenuInvitation ()
    {
    }

    public ushort Place { get; private init; }

    /// <summary>
    /// Only a hash of the code in the link, so nobody who reads the database can use the invitation.
    /// </summary>
    public string CodeHash { get; private init; } = null!;

    public DateTimeOffset ExpiresAt { get; private init; }

    public bool IsOpen (DateTimeOffset now) => now < ExpiresAt;

    internal static (MenuInvitation Invitation, string Code) Create (ushort place, DateTimeOffset now)
    {
        // Too long to guess. Only digits and letters, because some apps leave out other characters at the end of a link.
        var code = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(16));
        return (new() { Place = place, CodeHash = Hash(code), ExpiresAt = now + Lifespan }, code);
    }

    public static string Hash (string code) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(code)));
}
