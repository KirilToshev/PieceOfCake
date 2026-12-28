namespace PieceOfCake.Contracts.MenuFeature;

/// <summary>
/// Someone without an account only has a name. A user has an id and an email address.
/// </summary>
public record MenuPersonGetDto(ushort Place, Guid? UserId, string? Email, string? Name);
