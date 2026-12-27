using PieceOfCake.Application.DishFeature.Dtos;

namespace PieceOfCake.Application.MenuFeature.Dtos;

/// <summary>
/// The dish that one person eats at one meal.
/// </summary>
public record MealGetDto
{
    public required MealOfTheDayTypeDto MealOfTheDayType { get; init; }
    public required DishInCalenderDto Dish { get; init; }
}
