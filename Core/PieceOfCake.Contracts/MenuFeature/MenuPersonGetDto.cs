namespace PieceOfCake.Contracts.MenuFeature;

/// <summary>
/// Someone who eats from a menu.
/// </summary>
/// <param name="UserId">Empty for someone without an account.</param>
/// <param name="Name">For a user, the display name, or the email address when they have none.</param>
public record MenuPersonGetDto(ushort Place, Guid? UserId, string Name);
