using PieceOfCake.Contracts.DishFeature;

namespace PieceOfCake.Contracts.MenuFeature;
public record CalendarItemDto
{
    public required DateOnly Date { get; init; }
    public required IEnumerable<MealOfTheDayTypeCalendarDto> MealOfTheDayTypeDtos { get; init; }
}
