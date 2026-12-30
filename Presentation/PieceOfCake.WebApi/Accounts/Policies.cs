namespace PieceOfCake.WebApi.Accounts;

/// <summary>
/// The actions that not everyone may do. Controllers name one of these.
/// Who may do it is in <see cref="ServiceCollectionExtensions.AddAccounts"/>.
/// </summary>
public static class Policies
{
    public const string ManageProducts = nameof(ManageProducts);
    public const string ManageMeasureUnits = nameof(ManageMeasureUnits);
    public const string ManageMealTypes = nameof(ManageMealTypes);
    public const string ManageUsers = nameof(ManageUsers);
    public const string ManageAdmins = nameof(ManageAdmins);
}
