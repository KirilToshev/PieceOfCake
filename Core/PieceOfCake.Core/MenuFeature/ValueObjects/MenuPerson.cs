namespace PieceOfCake.Core.MenuFeature.ValueObjects;

/// <summary>
/// A user who eats from a menu. The place says which dish of each meal is theirs: place 1 has the first one.
/// </summary>
public record MenuPerson(ushort Place, Guid UserId);
