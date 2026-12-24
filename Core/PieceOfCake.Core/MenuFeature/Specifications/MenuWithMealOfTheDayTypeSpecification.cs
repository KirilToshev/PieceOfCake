using PieceOfCake.Core.Common.Specifications;
using PieceOfCake.Core.MenuFeature.Entities;
using System.Linq.Expressions;

namespace PieceOfCake.Core.MenuFeature.Specifications;

public class MenuWithMealOfTheDayTypeSpecification(Guid mealOfTheDayTypeId) : Specification<Menu>
{
    public override Expression<Func<Menu, bool>> ToExpression () =>
        menu => menu.MealOfTheDayTypes.Any(mt => mt.Id == mealOfTheDayTypeId);
}
