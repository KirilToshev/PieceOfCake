using System.Linq.Expressions;
using PieceOfCake.Core.Common.Enumerations;
using PieceOfCake.Core.Common.Specifications;
using PieceOfCake.Core.DishFeature.Entities;
using PieceOfCake.Core.IngredientFeature.Entities;

namespace PieceOfCake.Core.IngredientFeature.Specifications;

/// <summary>
/// The products that can be in a dish: the public ones and the private ones of the dish's owner, whoever changes the dish.
/// A dish without an owner can also keep the private ones that it already contains.
/// </summary>
public class ProductForDishSpecification : Specification<Product>
{
    private readonly Guid? _ownerId;
    private readonly List<Guid> _currentIds = [];

    public ProductForDishSpecification (Guid ownerId)
    {
        _ownerId = ownerId;
    }

    public ProductForDishSpecification (Dish dish)
    {
        _ownerId = dish.OwnerId;
        _currentIds = dish.Ingredients.Select(x => x.Product.Id).ToList();
    }

    public override Expression<Func<Product, bool>> ToExpression () =>
        product => product.Visibility == Visibility.Public
            || (_ownerId != null && product.OwnerId == _ownerId)
            || _currentIds.Contains(product.Id);
}
