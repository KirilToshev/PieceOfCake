using Microsoft.AspNetCore.Identity;

namespace PieceOfCake.DAL.Identity;

/// <summary>
/// An account, with its email address, password and settings. Core just knows the id of a user.
/// </summary>
public class User : IdentityUser<Guid>
{
    public UserSettings Settings { get; set; } = new();
}
