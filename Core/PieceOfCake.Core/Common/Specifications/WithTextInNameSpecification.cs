using System.Linq.Expressions;
using PieceOfCake.Core.Common.Entities;

namespace PieceOfCake.Core.Common.Specifications;

public class WithTextInNameSpecification<TEntity>(string text) : Specification<TEntity>
    where TEntity : class, INamed
{
    public override Expression<Func<TEntity, bool>> ToExpression () =>
        entity => ((string)entity.Name).Contains(text);
}
