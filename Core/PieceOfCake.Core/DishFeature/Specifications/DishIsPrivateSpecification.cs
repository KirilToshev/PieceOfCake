using System.Linq.Expressions;
using PieceOfCake.Core.Common.Specifications;
using PieceOfCake.Core.DishFeature.Entities;
using PieceOfCake.Core.DishFeature.Enumerations;

namespace PieceOfCake.Core.DishFeature.Specifications;

/// <summary>
/// The private dishes of everyone, so only for administrators.
/// </summary>
public class DishIsPrivateSpecification : Specification<Dish>
{
    public override Expression<Func<Dish, bool>> ToExpression () =>
        dish => dish.Visibility == DishVisibility.Private;
}
