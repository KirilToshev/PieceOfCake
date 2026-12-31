using PieceOfCake.Contracts.AccountFeature;
using PieceOfCake.Contracts.Common;
using PieceOfCake.Contracts.DishFeature;

namespace PieceOfCake.Contracts.MenuFeature;

public record MenuGetDto : IdDto<Guid>, IOwnedDto
{
    public required string? Name { get; init; }

    /// <summary>
    /// The user who created the menu. Empty for menus from before there were accounts.
    /// </summary>
    public required UserNameDto? Owner { get; init; }

    public required DateOnly StartDate { get; init; }
    public required DateOnly EndDate { get; init; }
    public required int DaysDifference { get; init; }
    public required ushort NumberOfPeople { get; init; }

    /// <summary>
    /// Everyone who eats from this menu. Empty places are not in the list.
    /// </summary>
    public required IEnumerable<MenuPersonGetDto> People { get; init; }

    /// <summary>
    /// The open invitations. Only for who can change the menu, and empty for others.
    /// </summary>
    public required IEnumerable<MenuInvitationGetDto> Invitations { get; init; }

    public required bool CanChange { get; init; }
    public IEnumerable<MealOfTheDayTypeDto> MealOfTheDayTypes { get; init; } = Enumerable.Empty<MealOfTheDayTypeDto>();
    public IEnumerable<CalendarItemDto> CalendarItems { get; init; } = Enumerable.Empty<CalendarItemDto>(); 
}
