namespace PieceOfCake.Contracts.IngredientFeature;

public record IngredientCreateDto
{
    public required float Quantity { get; init; }

    public required Guid MeasureUnitId { get; init; }

    /// <summary>
    /// The product. Empty when <see cref="ProductName"/> says which one.
    /// </summary>
    public Guid? ProductId { get; init; }

    /// <summary>
    /// For a product that isn't there yet. It is added together with the dish, as a private product of the dish's owner.
    /// </summary>
    public string? ProductName { get; init; }
}
