using PieceOfCake.Contracts.Common;

namespace PieceOfCake.Application.Common;

internal static class SearchExtensions
{
    private const int MaxResults = 10;

    /// <summary>
    /// For a search box: the exact name first, then the names that start with the text. Not more than ten.
    /// </summary>
    public static IReadOnlyCollection<TDto> BestMatches<TDto> (this IEnumerable<TDto> items, string text)
        where TDto : IdNameDto<Guid> =>
        items
            .OrderByDescending(x => x.Name.Equals(text, StringComparison.CurrentCultureIgnoreCase))
            .ThenByDescending(x => x.Name.StartsWith(text, StringComparison.CurrentCultureIgnoreCase))
            .ThenBy(x => x.Name, StringComparer.CurrentCulture)
            .Take(MaxResults)
            .ToArray().AsReadOnly();
}
