using CSharpFunctionalExtensions;
using PieceOfCake.Core.Common.Resources;
using PieceOfCake.Core.DishFeature.Entities;
using PieceOfCake.Core.MenuFeature.Calendar;

namespace PieceOfCake.Core.MenuFeature.CalculationStrategies;

/// <summary>
/// Random dishes, where people eat what is left of one before the next is cooked. Also of the dishes that the calendar has already.
/// </summary>
/// <param name="random">Decides the order of the dishes.</param>
public class DefaultMenuCalculationStrategy (IResources resources, Random random) : IMenuCalculationStrategy
{
    public Result<IReadOnlyCollection<CalendarItem>> Calculate (
        MenuCalendar calendar,
        IReadOnlyCollection<Dish> dishes,
        IReadOnlySet<Guid> refusedDishes)
    {
        var places = calendar.Places;
        var order = PutInOrder(calendar, dishes, refusedDishes);
        if (order.IsFailure)
            return order.ConvertFailure<IReadOnlyCollection<CalendarItem>>();

        var inOrder = order.Value;
        var timesCooked = dishes.ToDictionary(dish => dish.Id, _ => 0);
        // The servings that nobody has eaten yet, the oldest first.
        var leftovers = new List<Dish>();
        foreach (var (date, mealType, personIndex, keptDish) in places)
        {
            // In the first free meal, also when the same dish is planned again later. Nobody has to keep leftovers for days.
            var dish = keptDish ?? leftovers.Find(dish => IsFor(dish, mealType));
            if (dish is null)
            {
                // A dish only comes back after all others for this meal had their turn, also the refused ones.
                // Otherwise a small library gives the same dish all week.
                dish = inOrder.Where(dish => IsFor(dish, mealType)).MinBy(dish => timesCooked[dish.Id])!;
                timesCooked[dish.Id]++;
            }

            // Nothing is left of it, so it is cooked now.
            if (!leftovers.Remove(dish))
                leftovers.AddRange(Enumerable.Repeat(dish, dish.ServingSize - 1));
            calendar[date, mealType.Id, personIndex] = dish;
        }

        return Result.Success(calendar.Calendar);
    }

    public Result<IReadOnlyCollection<CalendarItem>> Replace (
        MenuCalendar calendar,
        IReadOnlyCollection<Dish> dishes,
        IReadOnlySet<Guid> refusedDishes) =>
        PutInOrder(calendar, dishes, refusedDishes).Map(inOrder =>
        {
            foreach (var (date, mealType, personIndex, _) in calendar.Places.Where(x => x.Dish is null))
                calendar[date, mealType.Id, personIndex] = inOrder.First(dish => IsFor(dish, mealType));
            return calendar.Calendar;
        });

    /// <summary>
    /// New dishes come first, then the ones that are in the menu anyway, and what people refused comes last.
    /// Fails when there is no dish for an empty place.
    /// </summary>
    private Result<List<Dish>> PutInOrder (MenuCalendar calendar, IReadOnlyCollection<Dish> dishes, IReadOnlySet<Guid> refusedDishes)
    {
        var alreadyPlanned = calendar.Dishes;
        var inOrder = dishes
            .OrderBy(dish => refusedDishes.Contains(dish.Id) ? 2 : alreadyPlanned.Contains(dish) ? 1 : 0)
            .ThenBy(_ => random.Next())
            .ToList();

        var mealTypes = calendar.Places.Where(x => x.Dish is null).Select(x => x.MealOfTheDayType).Distinct();
        var withoutDishes = mealTypes.Where(mealType => !inOrder.Any(dish => IsFor(dish, mealType))).ToList();
        return withoutDishes.Count == 0
            ? inOrder
            : Result.Failure<List<Dish>>(resources.GenereteSentence(
                x => x.UserErrors.MealsWithoutDishes,
                x => string.Join(", ", withoutDishes.Select(mealType => mealType.Name.Value))));
    }

    private static bool IsFor (Dish dish, MealOfTheDayType mealType) =>
        dish.MealOfTheDayTypes.Any(x => x.Id == mealType.Id);
}
