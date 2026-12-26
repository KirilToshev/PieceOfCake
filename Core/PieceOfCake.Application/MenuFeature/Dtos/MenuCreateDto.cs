namespace PieceOfCake.Application.MenuFeature.Dtos;

public record MenuCreateDto
{
    public required DateTime StartDate { get; init; }
    public required DateTime EndDate { get; init; }

    /// <summary>
    /// Everyone who eats from the menu. The number of people is the length of this list.
    /// </summary>
    public required IReadOnlyCollection<MenuPersonCreateDto> People { get; init; }

    public IEnumerable<Guid> MealOfTheDayTypes { get; init; } = Enumerable.Empty<Guid>();
}
