using PieceOfCake.Application.Common.Services;
using PieceOfCake.Contracts.IngredientFeature;

namespace PieceOfCake.Application.IngredientFeature.Services;

public interface IProductService : ICreateAndUpdateService<ProductGetDto, ProductCreateDto, ProductUpdateDto>
{
    /// <summary>
    /// For a search box: the products with this text in their name, the best matches first. Not more than ten.
    /// </summary>
    Task<IReadOnlyCollection<ProductGetDto>> SearchAsync (string? text, CancellationToken cancellationToken);
}
