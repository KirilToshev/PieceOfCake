using PieceOfCake.Application.Common.Services;
using PieceOfCake.Contracts.DishFeature;

namespace PieceOfCake.Application.DishFeature.Services;

public interface IDishService : ICreateAndUpdateService<DishDto, DishCreateDto, DishUpdateDto>
{
}
