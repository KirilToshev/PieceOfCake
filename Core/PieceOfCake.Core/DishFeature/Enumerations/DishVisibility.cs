namespace PieceOfCake.Core.DishFeature.Enumerations;

/// <summary>
/// Who can see a dish. <see cref="DishState"/> says where it is in the review.
/// </summary>
/// <remarks>
/// The database stores the names, so renaming one needs a migration.
/// </remarks>
public enum DishVisibility
{
    /// <summary>
    /// Only the owner and administrators, with the exceptions in docs/users.md.
    /// </summary>
    Private,

    /// <summary>
    /// Everyone.
    /// </summary>
    Public
}
