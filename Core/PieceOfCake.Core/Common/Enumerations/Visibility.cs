namespace PieceOfCake.Core.Common.Enumerations;

/// <summary>
/// Who can see a dish or a product.
/// </summary>
/// <remarks>
/// The database stores the names, so renaming one needs a migration.
/// </remarks>
public enum Visibility
{
    /// <summary>
    /// Only the owner and the people who look after the library. Who exactly is in docs/users.md.
    /// </summary>
    Private,

    /// <summary>
    /// Everyone.
    /// </summary>
    Public
}
