using PieceOfCake.Application.Common.Services;
using PieceOfCake.Contracts.DishFeature;

namespace PieceOfCake.Application.DishFeature.Services;

public interface IMealOfTheDayTypeService : 
    ICreateAndUpdateService<
        MealOfTheDayTypeDto,
        MealOfTheDayTypeCreateDto,
        MealOfTheDayTypeUpdateDto>
{
}
