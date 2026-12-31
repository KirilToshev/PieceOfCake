using System.Linq.Expressions;
using PieceOfCake.Core.Common.Enumerations;
using PieceOfCake.Core.Common.Specifications;
using PieceOfCake.Core.DishFeature.Entities;

namespace PieceOfCake.Core.DishFeature.Specifications;

/// <summary>
/// The private dishes of everyone. Combine it with their owner, unless an administrator asks for them.
/// </summary>
public class DishIsPrivateSpecification : Specification<Dish>
{
    public override Expression<Func<Dish, bool>> ToExpression () =>
        dish => dish.Visibility == Visibility.Private;
}
