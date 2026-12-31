using PieceOfCake.Core.Common.Specifications;
using PieceOfCake.Core.DishFeature.Entities;
using System.Linq.Expressions;

namespace PieceOfCake.Core.DishFeature.Specifications;

/// <summary>
/// Dishes with at least one of the given products.
/// </summary>
public class DishWithProductSpecification(params IEnumerable<Guid> productIds) : Specification<Dish>
{
    private readonly List<Guid> _productIds = productIds.ToList();

    public override Expression<Func<Dish, bool>> ToExpression () =>
        dish => dish.Ingredients.Any(i => _productIds.Contains(i.Product.Id));
}
