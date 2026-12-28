namespace PieceOfCake.Contracts.IngredientFeature;

public record IngredientDto
{
    public required float Quantity { get; init; }
    public required MeasureUnitGetDto MeasureUnit { get; init; }
    public required ProductGetDto Product { get; init; }
}
