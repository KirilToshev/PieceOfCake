using PieceOfCake.Contracts.Common;

namespace PieceOfCake.Contracts.IngredientFeature;

public record IngredientDto
{
    public required float Quantity { get; init; }
    public required MeasureUnitGetDto MeasureUnit { get; init; }
    public required IdNameDto<Guid> Product { get; init; }
}
