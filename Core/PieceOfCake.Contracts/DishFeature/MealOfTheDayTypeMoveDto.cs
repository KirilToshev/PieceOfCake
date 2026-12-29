namespace PieceOfCake.Contracts.DishFeature;

public record MealOfTheDayTypeMoveDto
{
    /// <summary>
    /// 1 is the first meal of the day.
    /// </summary>
    public required int Position { get; init; }
}
