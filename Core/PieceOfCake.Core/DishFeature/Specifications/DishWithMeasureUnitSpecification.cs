using PieceOfCake.Core.Common.Specifications;
using PieceOfCake.Core.DishFeature.Entities;
using System.Linq.Expressions;

namespace PieceOfCake.Core.DishFeature.Specifications;

public class DishWithMeasureUnitSpecification(Guid measureUnitId) : Specification<Dish>
{
    public override Expression<Func<Dish, bool>> ToExpression () =>
        dish => dish.Ingredients.Any(i => i.MeasureUnit.Id == measureUnitId);
}
