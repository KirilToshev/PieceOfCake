namespace PieceOfCake.DAL.Identity;

/// <summary>
/// The names of the claims that someone can give to a user. What each one allows is in docs/users.md.
/// </summary>
public static class Claims
{
    public const string CanEdit = "canEdit";
    public const string CanReview = "canReview";

    /// <summary>
    /// Allows an administrator to take the role away from others, and to give and take away this claim. Not part of the role,
    /// or every administrator could do that. The first one gets it from infra/main/first-admin.sql.
    /// </summary>
    public const string CanManageAdmin = "canManageAdmin";

    public static IReadOnlyList<string> All { get; } = [CanEdit, CanReview, CanManageAdmin];

    /// <summary>
    /// The value of a claim that someone has. Without the claim, they don't have the row at all.
    /// </summary>
    public const string Yes = "true";
}
