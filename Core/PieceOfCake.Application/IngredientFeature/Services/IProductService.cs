using PieceOfCake.Application.Common.Services;
using PieceOfCake.Contracts.IngredientFeature;

namespace PieceOfCake.Application.IngredientFeature.Services;

public interface IProductService : ICreateAndUpdateService<ProductGetDto, ProductCreateDto, ProductUpdateDto>
{
}
