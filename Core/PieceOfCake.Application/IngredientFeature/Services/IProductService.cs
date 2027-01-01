using CSharpFunctionalExtensions;
using PieceOfCake.Application.Common.Services;
using PieceOfCake.Contracts.Common;
using PieceOfCake.Contracts.IngredientFeature;

namespace PieceOfCake.Application.IngredientFeature.Services;

public interface IProductService : ICreateAndUpdateService<ProductGetDto, ProductCreateDto, ProductUpdateDto>
{
    /// <summary>
    /// The public or the private products that the user can see. Of the private ones, the user's own come first.
    /// </summary>
    Task<Result<PageDto<ProductGetDto>>> GetPageAsync (PageQueryDto query, bool isPrivate, CancellationToken cancellationToken);

    /// <summary>
    /// For the form of a dish: the products with this text in their name that can be in it, the best matches first. Not more than ten.
    /// These are the public ones and the private ones of the dish's owner. Nobody gets the private ones of others.
    /// </summary>
    /// <param name="dishId">The dish that the user changes. Empty for a new one.</param>
    Task<Result<IReadOnlyCollection<IdNameDto<Guid>>>> SearchAsync (string? text, Guid? dishId, CancellationToken cancellationToken);
}
