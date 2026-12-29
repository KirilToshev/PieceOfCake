using CSharpFunctionalExtensions;
using PieceOfCake.Application.Common.Services;
using PieceOfCake.Contracts.DishFeature;

namespace PieceOfCake.Application.DishFeature.Services;

public interface IMealOfTheDayTypeService : 
    ICreateAndUpdateService<
        MealOfTheDayTypeDto,
        MealOfTheDayTypeCreateDto,
        MealOfTheDayTypeUpdateDto>
{
    /// <param name="position">1 is the first meal of the day. A number that is too low or too high means the first or the last.</param>
    /// <returns>All meal types in their new order, because moving one also moves others.</returns>
    Task<Result<IReadOnlyCollection<MealOfTheDayTypeDto>>> MoveAsync (Guid id, int position, CancellationToken cancellationToken);
}
