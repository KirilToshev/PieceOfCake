using System.Linq.Expressions;

namespace PieceOfCake.Core.Common.Specifications;

/// <summary>
/// Replaces one exact parameter, so parameters of nested lambdas are left alone even if they have the same type.
/// </summary>
internal class ParameterReplacer(ParameterExpression oldParameter, ParameterExpression newParameter) : ExpressionVisitor
{
    protected override Expression VisitParameter (ParameterExpression node) =>
        node == oldParameter ? newParameter : base.VisitParameter(node);
}
