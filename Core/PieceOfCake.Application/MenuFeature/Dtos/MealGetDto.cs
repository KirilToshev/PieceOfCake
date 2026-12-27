using PieceOfCake.Application.DishFeature.Dtos;

namespace PieceOfCake.Application.MenuFeature.Dtos;

/// <summary>
/// The dish that one person eats at one meal. Someone in two menus can have two for the same meal type.
/// </summary>
public record MealGetDto
{
    public required Guid MenuId { get; init; }
    public required MealOfTheDayTypeDto MealOfTheDayType { get; init; }
    public required DishInCalenderDto Dish { get; init; }
}
