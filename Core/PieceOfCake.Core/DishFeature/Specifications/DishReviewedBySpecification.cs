using System.Linq.Expressions;
using PieceOfCake.Core.Common.Specifications;
using PieceOfCake.Core.DishFeature.Entities;

namespace PieceOfCake.Core.DishFeature.Specifications;

public class DishReviewedBySpecification(Guid userId) : Specification<Dish>
{
    public override Expression<Func<Dish, bool>> ToExpression () =>
        dish => dish.Review.ReviewerId == userId;
}
