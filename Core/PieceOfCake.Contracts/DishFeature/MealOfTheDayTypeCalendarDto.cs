using PieceOfCake.Contracts.Common;

namespace PieceOfCake.Contracts.DishFeature;

public record MealOfTheDayTypeCalendarDto : IdNameDto<Guid>
{
    public required IEnumerable<DishInCalenderDto> Dishes { get; init; }
}
