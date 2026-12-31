using PieceOfCake.Contracts.AccountFeature;
using PieceOfCake.Contracts.Common;
using PieceOfCake.Contracts.IngredientFeature;
using PieceOfCake.Core.Common.Enumerations;
using PieceOfCake.Core.IngredientFeature.Entities;

namespace PieceOfCake.Application.IngredientFeature.Dtos.Mapping;

public static class ProductMapping
{
    /// <param name="owner">Only used for a private product, because it doesn't matter who added a public one.</param>
    public static ProductGetDto MapToGetDto(this Product product, UserNameDto? owner, bool canChange)
    {
        return new ProductGetDto
        {
            Id = product.Id,
            Name = product.Name,
            IsPrivate = product.Visibility == Visibility.Private,
            Owner = product.Visibility == Visibility.Private ? owner : null,
            CanChange = canChange
        };
    }

    /// <summary>
    /// For where only the product itself matters, such as in a recipe.
    /// </summary>
    public static IdNameDto<Guid> MapToIdNameDto(this Product product) => new() { Id = product.Id, Name = product.Name };
}
