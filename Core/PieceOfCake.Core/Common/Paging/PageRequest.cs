using PieceOfCake.Core.Common.Specifications;

namespace PieceOfCake.Core.Common.Paging;

/// <summary>
/// Asks for one page of a list that is sorted by name.
/// </summary>
/// <param name="Size">How many items the page has at most.</param>
public sealed record PageRequest<TEntity> (int Size) where TEntity : class
{
    /// <summary>
    /// The API is open to the internet, so nobody can ask for a whole table at once.
    /// </summary>
    public const int MaxSize = 50;

    /// <summary>
    /// What the list contains. Everything when it is null.
    /// </summary>
    public Specification<TEntity>? Filter { get; init; }

    /// <summary>
    /// Only the items with this text in their name: the exact name first, then the names that start with it.
    /// </summary>
    public string? Text { get; init; }

    /// <summary>
    /// These items come before all others, also before better matches.
    /// </summary>
    public Specification<TEntity>? First { get; init; }

    /// <summary>
    /// Where the page before this one ended. Null for the first page.
    /// </summary>
    public PagePosition? After { get; init; }
}
