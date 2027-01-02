namespace PieceOfCake.Contracts.MenuFeature;

/// <summary>
/// One day of a calendar that an app sends to the API. It gets a <see cref="CalendarItemDto"/> back, which also has the names.
/// </summary>
/// <param name="Meals">One for each meal type of the menu.</param>
public record CalendarDayDto(DateOnly Date, IReadOnlyCollection<CalendarMealDto> Meals);

/// <param name="Dishes">The ids of the dishes, one for each place in the menu and in that order.</param>
public record CalendarMealDto(Guid MealOfTheDayTypeId, IReadOnlyCollection<Guid> Dishes);
