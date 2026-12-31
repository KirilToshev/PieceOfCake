namespace PieceOfCake.Web.Accounts;

/// <summary>
/// The rules that pages can name in their [Authorize]. The API has its own, and does the real check.
/// </summary>
public static class Policies
{
    public const string CanEdit = "canEdit";
    public const string CanReview = "canReview";
    public const string ManageUsers = "manageUsers";
}
