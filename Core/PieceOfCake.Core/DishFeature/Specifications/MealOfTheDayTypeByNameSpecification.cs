using PieceOfCake.Core.Common.Specifications;
using PieceOfCake.Core.Common.ValueObjects;
using PieceOfCake.Core.DishFeature.Entities;
using System.Linq.Expressions;

namespace PieceOfCake.Core.DishFeature.Specifications;

public class MealOfTheDayTypeByNameSpecification(Name name) : Specification<MealOfTheDayType>
{
    public override Expression<Func<MealOfTheDayType, bool>> ToExpression () =>
        mealType => mealType.Name.Equals(name);
}
