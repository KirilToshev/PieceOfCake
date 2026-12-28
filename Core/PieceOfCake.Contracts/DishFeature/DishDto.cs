using PieceOfCake.Contracts.Common;
using PieceOfCake.Contracts.IngredientFeature;

namespace PieceOfCake.Contracts.DishFeature;

public record DishDto : IdNameDto<Guid>, IOwnedDto
{
    public required string Description { get; init; }
    public required int ServingSize { get; init; }
    public required IEnumerable<MealOfTheDayTypeDto> MealOfTheDayTypes { get; init; }
    public required string DishState { get; init; }
    public required bool CanChange { get; init; }
    public required IEnumerable<IngredientDto> Ingredients { get; init; }
}
