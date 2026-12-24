using PieceOfCake.Core.Common.Specifications;
using PieceOfCake.Core.MenuFeature.Entities;
using System.Linq.Expressions;

namespace PieceOfCake.Core.MenuFeature.Specifications;

public class MenuWithDishSpecification(Guid dishId) : Specification<Menu>
{
    public override Expression<Func<Menu, bool>> ToExpression () =>
        menu => menu.Dishes.Any(d => d.Id == dishId);
}
