namespace PieceOfCake.WebApi.Accounts;

/// <summary>
/// The actions that not everyone may do. Controllers name one of these.
/// Which roles may do it is in <see cref="ServiceCollectionExtensions.AddAccounts"/>.
/// </summary>
public static class Policies
{
    public const string ManageProducts = nameof(ManageProducts);
    public const string ManageMeasureUnits = nameof(ManageMeasureUnits);
    public const string ManageMealTypes = nameof(ManageMealTypes);
    public const string ManageRoles = nameof(ManageRoles);
}
