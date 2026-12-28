namespace PieceOfCake.DAL.Identity;

/// <summary>
/// The names of the claims that administrators can give to a user. What each one allows is in docs/users.md.
/// </summary>
public static class Claims
{
    public const string CanEdit = "canEdit";
    public const string CanReview = "canReview";

    public static IReadOnlyList<string> All { get; } = [CanEdit, CanReview];

    /// <summary>
    /// The value of a claim that someone has. Without the claim, they don't have the row at all.
    /// </summary>
    public const string Yes = "true";
}
