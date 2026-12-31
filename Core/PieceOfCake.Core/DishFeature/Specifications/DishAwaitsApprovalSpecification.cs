using System.Linq.Expressions;
using PieceOfCake.Core.Common.Specifications;
using PieceOfCake.Core.DishFeature.Entities;

namespace PieceOfCake.Core.DishFeature.Specifications;

public class DishAwaitsApprovalSpecification : Specification<Dish>
{
    public override Expression<Func<Dish, bool>> ToExpression () =>
        dish => dish.Review.RequestedAt != null;
}
