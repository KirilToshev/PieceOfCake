using System.Linq.Expressions;

namespace PieceOfCake.Core.Common.Specifications;

internal class AndSpecification<TEntity>(Specification<TEntity> left, Specification<TEntity> right) : Specification<TEntity>
    where TEntity : class
{
    public override Expression<Func<TEntity, bool>> ToExpression ()
    {
        var leftExpression = left.ToExpression();
        var rightExpression = right.ToExpression();
        var parameter = leftExpression.Parameters[0];
        var rightBody = new ParameterReplacer(rightExpression.Parameters[0], parameter).Visit(rightExpression.Body);

        return Expression.Lambda<Func<TEntity, bool>>(
            Expression.AndAlso(leftExpression.Body, rightBody), parameter);
    }
}
