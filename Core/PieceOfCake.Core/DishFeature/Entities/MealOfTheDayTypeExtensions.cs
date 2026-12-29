namespace PieceOfCake.Core.DishFeature.Entities;

public static class MealOfTheDayTypeExtensions
{
    /// <summary>
    /// The first meal of the day first. Two have the same position when people added them at the same moment. Then the name decides.
    /// </summary>
    public static IEnumerable<MealOfTheDayType> InOrder (this IEnumerable<MealOfTheDayType> mealOfTheDayTypes) =>
        mealOfTheDayTypes.OrderBy(x => x.Position).ThenBy(x => x.Name.Value);
}
