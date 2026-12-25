using PieceOfCake.Core.Common.Specifications;
using PieceOfCake.Core.Common.ValueObjects;
using PieceOfCake.Core.IngredientFeature.Entities;
using System.Linq.Expressions;

namespace PieceOfCake.Core.IngredientFeature.Specifications;

public class ProductByNameSpecification(Name name) : Specification<Product>
{
    public override Expression<Func<Product, bool>> ToExpression () =>
        product => product.Name.Equals(name);
}
