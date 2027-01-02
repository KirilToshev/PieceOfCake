namespace PieceOfCake.Client.Menus;

/// <summary>
/// One day in the calendar of a menu.
/// </summary>
public record MenuDay(DateOnly Date, string Title, bool IsToday, IReadOnlyList<MenuMeal> Meals);

public record MenuMeal(string Name, IReadOnlyList<MenuDish> Dishes);

/// <param name="People">The numbers of the places that eat it, or that everyone does. Empty in a menu for one person.</param>
/// <param name="Choice">Only while the user chooses the dishes of a menu.</param>
/// <param name="ForEveryone">Only while the user chooses, and when others eat something else at this meal.</param>
public record MenuDish(Guid Id, string Name, string? People, DishChoice? Choice = null, DishForEveryone? ForEveryone = null);

/// <summary>
/// What the user applies to everyone: this dish, at one meal.
/// </summary>
public record DishForEveryone(DateOnly Date, Guid MealTypeId, Guid DishId);
