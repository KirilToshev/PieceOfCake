using PieceOfCake.Contracts.IngredientFeature;

namespace PieceOfCake.Contracts.DishFeature;

public record DishCreateDto
{
    public required string Name { get; init; }
    public required string Description { get; init; }
    public required byte ServingSize { get; init; }
    public IEnumerable<Guid> MealOfTheDayTypeIds { get; init; } = Enumerable.Empty<Guid>();
    public IEnumerable<IngredientCreateDto> IngredientsDtos { get; init; } = Enumerable.Empty<IngredientCreateDto>();

    /// <summary>
    /// All pictures of the dish, in their order: the ones it has, and new ones that you uploaded.
    /// Without this list, a dish keeps the pictures it has.
    /// </summary>
    public IReadOnlyList<Guid>? PictureIds { get; init; }
}
