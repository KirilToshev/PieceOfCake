using CSharpFunctionalExtensions;
using PieceOfCake.Core.DishFeature.Entities;
using PieceOfCake.Core.MenuFeature.Calendar;

namespace PieceOfCake.Core.MenuFeature.CalculationStrategies;
public interface IMenuCalculationStrategy
{
    /// <summary>
    /// Fills the empty places of a calendar. The dishes that it has already stay where they are.
    /// </summary>
    /// <param name="dishes">What the menu may be planned from.</param>
    /// <param name="refusedDishes">The ids of the dishes that people just chose to replace.</param>
    Result<IReadOnlyCollection<CalendarItem>> Calculate (
        MenuCalendar calendar,
        IReadOnlyCollection<Dish> dishes,
        IReadOnlySet<Guid> refusedDishes);

    /// <summary>
    /// Fills the empty places of a calendar with one other dish, also when it has to be cooked more than once for that.
    /// Only a meal that it doesn't suit gets another one. What is left of the other dishes isn't used.
    /// </summary>
    /// <param name="dishes">What the menu may be planned from.</param>
    /// <param name="refusedDishes">The ids of the dishes that people just chose to replace.</param>
    Result<IReadOnlyCollection<CalendarItem>> Replace (
        MenuCalendar calendar,
        IReadOnlyCollection<Dish> dishes,
        IReadOnlySet<Guid> refusedDishes);
}
