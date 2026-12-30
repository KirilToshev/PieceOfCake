using PieceOfCake.Client.Common;

namespace PieceOfCake.Client.Menus;

/// <summary>
/// A place in a menu, for its owner.
/// </summary>
/// <param name="Name">Who eats there, or that it is free.</param>
/// <param name="Removal">Empty for a free place.</param>
public record MenuPlace(ushort Number, string Name, DeleteViewModel? Removal);
