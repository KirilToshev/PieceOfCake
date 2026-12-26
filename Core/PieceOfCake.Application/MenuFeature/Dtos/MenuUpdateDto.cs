using PieceOfCake.Application.Common.Dtos;

namespace PieceOfCake.Application.MenuFeature.Dtos;

public record MenuUpdateDto : IUpdateDto
{
    public required Guid Id { get; init; }
    public required DateTime StartDate { get; init; }
    public required DateTime EndDate { get; init; }

    /// <summary>
    /// Can be higher than the number of people in the menu, to get empty places.
    /// </summary>
    public required ushort NumberOfPeople { get; init; }

    public IEnumerable<Guid> MealOfTheDayTypes { get; init; } = Enumerable.Empty<Guid>();
}
