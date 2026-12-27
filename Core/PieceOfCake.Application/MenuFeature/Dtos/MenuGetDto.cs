using PieceOfCake.Application.Common.Dtos;
using PieceOfCake.Application.DishFeature.Dtos;

namespace PieceOfCake.Application.MenuFeature.Dtos;

public record MenuGetDto : IdDto<Guid>, IOwnedDto
{
    public required string? Name { get; init; }
    public required DateOnly StartDate { get; init; }
    public required DateOnly EndDate { get; init; }
    public required int DaysDifference { get; init; }
    public required ushort NumberOfPeople { get; init; }

    /// <summary>
    /// Everyone who eats from this menu. Empty places are not in the list.
    /// </summary>
    public required IEnumerable<MenuPersonGetDto> People { get; init; }

    public required bool CanChange { get; init; }
    public IEnumerable<MealOfTheDayTypeDto> MealOfTheDayTypes { get; init; } = Enumerable.Empty<MealOfTheDayTypeDto>();
    public IEnumerable<CalendarItemDto> CalendarItems { get; init; } = Enumerable.Empty<CalendarItemDto>(); 
}
