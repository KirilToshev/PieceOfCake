namespace PieceOfCake.Application.MenuFeature.Dtos;

/// <summary>
/// What one person eats from one menu on a date.
/// </summary>
public record MenuMealsGetDto
{
    public required MenuTitleDto Menu { get; init; }
    public required IEnumerable<MealGetDto> Meals { get; init; }
}
