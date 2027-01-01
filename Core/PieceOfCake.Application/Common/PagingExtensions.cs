using CSharpFunctionalExtensions;
using PieceOfCake.Contracts.Common;
using PieceOfCake.Core.Common.Paging;
using PieceOfCake.Core.Common.Resources;

namespace PieceOfCake.Application.Common;

internal static class PagingExtensions
{
    /// <summary>
    /// Checks what the app asks for. What the list contains still has to be added.
    /// </summary>
    public static Result<PageRequest<TEntity>> ToPageRequest<TEntity> (this PageQueryDto query, IResources resources)
        where TEntity : class
    {
        if (query.Size is < 1 or > PageRequest<TEntity>.MaxSize)
            return Result.Failure<PageRequest<TEntity>>(resources.GenereteSentence(
                x => x.UserErrors.PageSizeIsInvalid, x => PageRequest<TEntity>.MaxSize.ToString()));

        var request = new PageRequest<TEntity>(query.Size) { Text = query.Text?.Trim() };
        return string.IsNullOrEmpty(query.After)
            ? request
            : PagePosition.FromToken(query.After, resources).Map(after => request with { After = after });
    }

    public static PageDto<TDto> ToPageDto<TEntity, TDto> (this Page<TEntity> page, IReadOnlyCollection<TDto> items)
        where TEntity : class =>
        new() { Items = items, Next = page.End?.ToToken() };
}
