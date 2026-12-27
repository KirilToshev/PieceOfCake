using System.Linq.Expressions;
using PieceOfCake.Core.Common.Specifications;
using PieceOfCake.Core.DishFeature.Entities;

namespace PieceOfCake.Core.DishFeature.Specifications;

/// <summary>
/// Dishes in at least one menu that isn't of this user. Menus without an owner count too.
/// </summary>
public class DishInMenuOfOthersSpecification(Guid userId) : Specification<Dish>
{
    public override Expression<Func<Dish, bool>> ToExpression () =>
        dish => dish.Menus.Any(menu => menu.OwnerId != userId);
}
