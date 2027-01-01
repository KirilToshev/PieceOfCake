using System.Buffers.Text;
using System.Globalization;
using System.Text;
using CSharpFunctionalExtensions;
using PieceOfCake.Core.Common.Resources;

namespace PieceOfCake.Core.Common.Paging;

/// <summary>
/// Where a page ended: what the list is sorted by, taken from the last item. The next page is everything behind it.
/// </summary>
/// <remarks>
/// It holds the values and not only the id, so it still works after that item was renamed or deleted.
/// </remarks>
/// <param name="Rank">The group of the item in the list. Only the repository knows what it means.</param>
public sealed record PagePosition (int Rank, string Name, Guid Id)
{
    private const char Separator = '|';

    /// <summary>
    /// For the apps, which send it back to get the next page. They shouldn't read it, so it can change later.
    /// </summary>
    public string ToToken () =>
        Base64Url.EncodeToString(Encoding.UTF8.GetBytes(
            string.Join(Separator, Rank.ToString(CultureInfo.InvariantCulture), Id.ToString("N"), Name)));

    /// <summary>
    /// The token can be changed by anyone. That is harmless, because it only says where to start in what the user can see anyway.
    /// </summary>
    public static Result<PagePosition> FromToken (string token, IResources resources)
    {
        if (Base64Url.IsValid(token))
        {
            // The name comes last, because it can contain the separator.
            var parts = Encoding.UTF8.GetString(Base64Url.DecodeFromChars(token)).Split(Separator, 3);
            if (parts.Length == 3
                && int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var rank)
                && Guid.TryParseExact(parts[1], "N", out var id))
                return new PagePosition(rank, parts[2], id);
        }

        return Result.Failure<PagePosition>(resources.GenereteSentence(x => x.UserErrors.PageNotFound));
    }
}
