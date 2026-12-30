using System.Linq.Expressions;
using PieceOfCake.Core.Common.Specifications;
using PieceOfCake.Core.DishFeature.Entities;

namespace PieceOfCake.Core.DishFeature.Specifications;

public class DishWithTextInNameSpecification(string text) : Specification<Dish>
{
    public override Expression<Func<Dish, bool>> ToExpression () =>
        dish => ((string)dish.Name).Contains(text);
}
