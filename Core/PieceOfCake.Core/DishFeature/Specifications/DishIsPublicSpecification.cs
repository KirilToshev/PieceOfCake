using System.Linq.Expressions;
using PieceOfCake.Core.Common.Specifications;
using PieceOfCake.Core.DishFeature.Entities;
using PieceOfCake.Core.DishFeature.Enumerations;

namespace PieceOfCake.Core.DishFeature.Specifications;

public class DishIsPublicSpecification : Specification<Dish>
{
    public override Expression<Func<Dish, bool>> ToExpression () =>
        dish => dish.Visibility == DishVisibility.Public;
}
