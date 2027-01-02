using PieceOfCake.Core.DishFeature.Entities;

namespace PieceOfCake.Core.MenuFeature.Calendar;

/// <summary>
/// A calendar that a menu could get. The menu itself doesn't change until someone accepts it.
/// </summary>
/// <param name="Dishes">Every dish in the calendar.</param>
public record MenuProposal(IReadOnlyCollection<CalendarItem> Calendar, IReadOnlyCollection<Dish> Dishes);
