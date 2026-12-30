namespace PieceOfCake.Contracts.MenuFeature;

public record MenuCreateDto
{
    /// <summary>
    /// Optional, to tell menus apart.
    /// </summary>
    public string? Name { get; init; }

    public required DateTime StartDate { get; init; }
    public required DateTime EndDate { get; init; }

    /// <summary>
    /// Who eats from the menu. Others can get a free place later.
    /// </summary>
    public required IReadOnlyCollection<MenuPersonCreateDto> People { get; init; }

    /// <summary>
    /// Can be higher than the number of people in the list, to get free places. Without it, there is a place for everyone in the list.
    /// </summary>
    public ushort? NumberOfPeople { get; init; }

    public IEnumerable<Guid> MealOfTheDayTypes { get; init; } = Enumerable.Empty<Guid>();
}
