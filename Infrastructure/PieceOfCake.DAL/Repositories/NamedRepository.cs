using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using PieceOfCake.Core.Common.Entities;
using PieceOfCake.Core.Common.Paging;
using PieceOfCake.Core.Common.Persistence;
using PieceOfCake.Core.Common.Specifications;

namespace PieceOfCake.DAL.Repositories;

internal abstract class NamedRepository<TEntity>(PocDbContext context) : GenericRepository<TEntity>(context), INamedRepository<TEntity>
    where TEntity : GuidEntity, INamed
{
    private const int MatchRanks = 3;

    private sealed class Ranked
    {
        public required TEntity Entity { get; init; }
        public required int Rank { get; init; }
    }

    /// <remarks>
    /// The database does all sorting and comparing, also of the position. It puts names in another order than .NET,
    /// and mixing the two would skip items.
    /// </remarks>
    public async Task<Page<TEntity>> GetPageAsync (PageRequest<TEntity> request, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(request.Size);

        IQueryable<TEntity> entities = Entities;
        if (request.Filter is not null)
            entities = entities.Where(request.Filter.ToExpression());
        if (!string.IsNullOrEmpty(request.Text))
            entities = entities.Where(new WithTextInNameSpecification<TEntity>(request.Text).ToExpression());

        var ranked = entities.Select(RankBy(request));
        if (request.After is { } after)
            // SQL Server can't compare several columns at once, so this is (Rank, Name, Id) > after, written out.
            ranked = ranked.Where(x => x.Rank > after.Rank
                || (x.Rank == after.Rank && (string.Compare((string)x.Entity.Name, after.Name) > 0
                    || ((string)x.Entity.Name == after.Name && x.Entity.Id.CompareTo(after.Id) > 0))));

        // One more than asked for, to know if there is a next page. The id gives items with the same name a fixed order.
        var found = await ranked
            .OrderBy(x => x.Rank).ThenBy(x => (string)x.Entity.Name).ThenBy(x => x.Entity.Id)
            .Take(request.Size + 1)
            .ToListAsync(cancellationToken);

        var page = found.Take(request.Size).ToList();
        var end = found.Count > request.Size ? page[^1] : null;
        return new Page<TEntity>(
            [.. page.Select(x => x.Entity)],
            end is null ? null : new PagePosition(end.Rank, end.Entity.Name, end.Entity.Id));
    }

    /// <summary>
    /// The lowest rank comes first. The items of <see cref="PageRequest{TEntity}.First"/> have 0 to 2, depending on how well
    /// the name matches, and all others have 3 to 5.
    /// </summary>
    private static Expression<Func<TEntity, Ranked>> RankBy (PageRequest<TEntity> request)
    {
        var text = request.Text;
        Expression<Func<TEntity, int>> match = string.IsNullOrEmpty(text)
            ? entity => 0
            : entity => (string)entity.Name == text ? 0 : ((string)entity.Name).StartsWith(text) ? 1 : 2;
        var parameter = match.Parameters[0];

        var rank = match.Body;
        if (request.First?.ToExpression() is { } first)
            rank = Expression.Add(rank, Expression.Condition(
                new ParameterReplacer(first.Parameters[0], parameter).Visit(first.Body),
                Expression.Constant(0), Expression.Constant(MatchRanks)));

        return Expression.Lambda<Func<TEntity, Ranked>>(
            Expression.MemberInit(
                Expression.New(typeof(Ranked)),
                Expression.Bind(typeof(Ranked).GetProperty(nameof(Ranked.Entity))!, parameter),
                Expression.Bind(typeof(Ranked).GetProperty(nameof(Ranked.Rank))!, rank)),
            parameter);
    }
}
