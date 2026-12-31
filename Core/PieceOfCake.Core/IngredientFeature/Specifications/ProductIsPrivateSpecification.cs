using System.Linq.Expressions;
using PieceOfCake.Core.Common.Enumerations;
using PieceOfCake.Core.Common.Specifications;
using PieceOfCake.Core.IngredientFeature.Entities;

namespace PieceOfCake.Core.IngredientFeature.Specifications;

/// <summary>
/// The private products of everyone.
/// </summary>
public class ProductIsPrivateSpecification : Specification<Product>
{
    public override Expression<Func<Product, bool>> ToExpression () =>
        product => product.Visibility == Visibility.Private;
}
