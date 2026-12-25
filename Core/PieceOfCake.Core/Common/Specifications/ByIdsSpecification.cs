using PieceOfCake.Core.Common.Entities;
using System.Linq.Expressions;

namespace PieceOfCake.Core.Common.Specifications;

public class ByIdsSpecification<TEntity>(IEnumerable<Guid> ids) : Specification<TEntity>
    where TEntity : GuidEntity
{
    private readonly List<Guid> _ids = ids.Distinct().ToList();

    public override Expression<Func<TEntity, bool>> ToExpression () =>
        entity => _ids.Contains(entity.Id);
}
