using PieceOfCake.Core.Common.Specifications;
using PieceOfCake.Core.DishFeature.Entities;
using System.Linq.Expressions;

namespace PieceOfCake.Core.DishFeature.Specifications;

public class DishWithProductSpecification(Guid productId) : Specification<Dish>
{
    public override Expression<Func<Dish, bool>> ToExpression () =>
        dish => dish.Ingredients.Any(i => i.Product.Id == productId);
}
