namespace PieceOfCake.DAL.Identity;

/// <summary>
/// The names of the roles. There is only one, because other users get what they may do from their <see cref="Claims"/>.
/// </summary>
public static class Roles
{
    public const string Admin = "admin";
}
