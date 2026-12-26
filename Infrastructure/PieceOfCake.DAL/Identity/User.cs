using Microsoft.AspNetCore.Identity;

namespace PieceOfCake.DAL.Identity;

/// <summary>
/// An account, with its email address and password. Only used for signing in: Core just knows the id of a user.
/// </summary>
public class User : IdentityUser<Guid>;
