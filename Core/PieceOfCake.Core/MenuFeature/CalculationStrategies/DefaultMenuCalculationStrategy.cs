using CSharpFunctionalExtensions;
using PieceOfCake.Core.Common.Resources;
using PieceOfCake.Core.DishFeature.Entities;
using PieceOfCake.Core.MenuFeature.Calendar;

namespace PieceOfCake.Core.MenuFeature.CalculationStrategies;

/// <summary>
/// Random dishes, where people eat what is left of one before the next is cooked.
/// </summary>
/// <param name="random">Decides the order of the dishes.</param>
public class DefaultMenuCalculationStrategy (IResources resources, Random random) : IMenuCalculationStrategy
{
    public Result<IReadOnlyCollection<CalendarItem>> Calculate (
        MenuCalendar calendar,
        IReadOnlyCollection<Dish> dishes,
        IReadOnlySet<Guid> refusedDishes)
    {
        // New dishes come first, then the ones that are in the menu anyway, and what people refused comes last.
        var alreadyPlanned = calendar.Dishes;
        var inOrder = dishes
            .OrderBy(dish => refusedDishes.Contains(dish.Id) ? 2 : alreadyPlanned.Contains(dish) ? 1 : 0)
            .ThenBy(_ => random.Next())
            .ToList();

        var places = calendar.EmptyPlaces;
        var mealTypes = places.Select(x => x.MealOfTheDayType).Distinct().ToList();
        var withoutDishes = mealTypes.Where(mealType => !inOrder.Any(dish => IsFor(dish, mealType))).ToList();
        if (withoutDishes.Count > 0)
            return Result.Failure<IReadOnlyCollection<CalendarItem>>(resources.GenereteSentence(
                x => x.UserErrors.MealsWithoutDishes,
                x => string.Join(", ", withoutDishes.Select(mealType => mealType.Name.Value))));

        var timesCooked = dishes.ToDictionary(dish => dish.Id, _ => 0);
        // The servings that nobody has eaten yet, the oldest first.
        var leftovers = new List<Dish>();
        foreach (var (date, mealType, personIndex) in places)
        {
            var serving = leftovers.FindIndex(dish => IsFor(dish, mealType));
            if (serving < 0)
            {
                // A dish only comes back after all others for this meal had their turn, also the refused ones.
                // Otherwise a small library gives the same dish all week.
                var dish = inOrder.Where(dish => IsFor(dish, mealType)).MinBy(dish => timesCooked[dish.Id])!;
                timesCooked[dish.Id]++;
                serving = leftovers.Count;
                leftovers.AddRange(Enumerable.Repeat(dish, dish.ServingSize));
            }

            calendar[date, mealType.Id, personIndex] = leftovers[serving];
            leftovers.RemoveAt(serving);
        }

        return Result.Success(calendar.Calendar);
    }

    private static bool IsFor (Dish dish, MealOfTheDayType mealType) =>
        dish.MealOfTheDayTypes.Any(x => x.Id == mealType.Id);
}
