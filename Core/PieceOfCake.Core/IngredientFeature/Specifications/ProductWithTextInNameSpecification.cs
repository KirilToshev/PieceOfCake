using PieceOfCake.Core.Common.Specifications;
using PieceOfCake.Core.IngredientFeature.Entities;
using System.Linq.Expressions;

namespace PieceOfCake.Core.IngredientFeature.Specifications;

public class ProductWithTextInNameSpecification(string text) : Specification<Product>
{
    public override Expression<Func<Product, bool>> ToExpression () =>
        product => ((string)product.Name).Contains(text);
}
