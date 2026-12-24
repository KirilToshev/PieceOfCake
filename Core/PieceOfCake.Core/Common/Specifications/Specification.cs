using System.Linq.Expressions;

namespace PieceOfCake.Core.Common.Specifications;

/// <summary>
/// A named, reusable business criterion.
/// Repositories translate it to SQL, and it can also be checked in memory.
/// </summary>
/// <remarks>
/// Text comparison follows the database collation in SQL, but is case-sensitive in memory.
/// </remarks>
public abstract class Specification<TEntity> where TEntity : class
{
    public abstract Expression<Func<TEntity, bool>> ToExpression ();

    public bool IsSatisfiedBy (TEntity entity) => ToExpression().Compile().Invoke(entity);

    public Specification<TEntity> And (Specification<TEntity> specification) =>
        new AndSpecification<TEntity>(this, specification);

    public Specification<TEntity> Or (Specification<TEntity> specification) =>
        new OrSpecification<TEntity>(this, specification);
}
