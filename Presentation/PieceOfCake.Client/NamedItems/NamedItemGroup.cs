namespace PieceOfCake.Client.NamedItems;

/// <summary>
/// A section of a <see cref="NamedItemListViewModel"/>.
/// </summary>
/// <param name="Title">Empty when the list has only one section.</param>
/// <param name="Help">What the title means.</param>
public record NamedItemGroup(string? Title, string? Help, IReadOnlyList<NamedItemViewModel> Items);
