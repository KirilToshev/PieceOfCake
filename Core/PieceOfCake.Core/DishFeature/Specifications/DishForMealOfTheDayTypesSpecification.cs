using PieceOfCake.Core.Common.Specifications;
using PieceOfCake.Core.DishFeature.Entities;
using System.Linq.Expressions;

namespace PieceOfCake.Core.DishFeature.Specifications;

/// <summary>
/// Dishes suitable for at least one of the given meal types.
/// </summary>
public class DishForMealOfTheDayTypesSpecification(IEnumerable<Guid> mealOfTheDayTypeIds) : Specification<Dish>
{
    private readonly List<Guid> _mealOfTheDayTypeIds = mealOfTheDayTypeIds.Distinct().ToList();

    public override Expression<Func<Dish, bool>> ToExpression () =>
        dish => dish.MealOfTheDayTypes.Any(mt => _mealOfTheDayTypeIds.Contains(mt.Id));
}
