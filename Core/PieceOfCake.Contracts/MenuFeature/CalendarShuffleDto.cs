namespace PieceOfCake.Contracts.MenuFeature;

/// <summary>
/// Asks for other dishes, in place of the ones that people didn't select.
/// </summary>
public record CalendarShuffleDto
{
    /// <summary>
    /// The date for the user, because it can already be tomorrow for the server. When the menu has a calendar, the days before it stay as they are.
    /// </summary>
    public required DateOnly Today { get; init; }

    /// <summary>
    /// The calendar that the user sees now: all days of the previous proposal. Empty to start with what the menu has.
    /// </summary>
    public IReadOnlyCollection<CalendarDayDto> Days { get; init; } = [];

    /// <summary>
    /// The dishes that stay, each on one day. What is left of them is planned first on the other days.
    /// Without any, the whole menu gets other dishes.
    /// </summary>
    public IReadOnlyCollection<DishOnDayDto> SelectedDishes { get; init; } = [];

    /// <summary>
    /// To replace nothing but this dish. Everything else stays then, also what isn't selected.
    /// </summary>
    public DishOnDayDto? OnlyDish { get; init; }
}

/// <summary>
/// A dish on one day, in all its meals there.
/// </summary>
public record DishOnDayDto(DateOnly Date, Guid DishId);
