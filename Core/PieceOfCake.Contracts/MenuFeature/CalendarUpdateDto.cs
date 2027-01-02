namespace PieceOfCake.Contracts.MenuFeature;

/// <summary>
/// The calendar that a menu should get.
/// </summary>
public record CalendarUpdateDto
{
    /// <summary>
    /// The date for the user, because it can already be tomorrow for the server. When the menu has a calendar, the days before it stay as they are.
    /// </summary>
    public required DateOnly Today { get; init; }

    /// <summary>
    /// All days of the menu, usually from the last shuffle.
    /// </summary>
    public required IReadOnlyCollection<CalendarDayDto> Days { get; init; }
}
