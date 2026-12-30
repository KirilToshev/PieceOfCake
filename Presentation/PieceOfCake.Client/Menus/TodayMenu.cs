namespace PieceOfCake.Client.Menus;

/// <summary>
/// What the user eats today from one menu.
/// </summary>
/// <param name="Title">The name of the menu, or its period when it has none.</param>
/// <param name="OtherOwner">The email address of the owner. Empty when that is the user.</param>
public record TodayMenu(Guid Id, string Title, string? OtherOwner, IReadOnlyList<MenuMeal> Meals);
