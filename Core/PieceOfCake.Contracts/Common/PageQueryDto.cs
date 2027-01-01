namespace PieceOfCake.Contracts.Common;

/// <summary>
/// Asks for one page of a list that is sorted by name.
/// </summary>
public record PageQueryDto
{
    /// <summary>
    /// Only the items with this text in their name, the best matches first.
    /// </summary>
    public string? Text { get; init; }

    /// <summary>
    /// The <see cref="PageDto{T}.Next"/> of the page before this one. Empty for the first page.
    /// </summary>
    public string? After { get; init; }

    /// <summary>
    /// How many items the page has at most: 1 to 50.
    /// </summary>
    public int Size { get; init; } = 20;
}
