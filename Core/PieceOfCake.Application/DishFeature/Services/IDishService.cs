using CSharpFunctionalExtensions;
using PieceOfCake.Application.Common.Services;
using PieceOfCake.Contracts.DishFeature;

namespace PieceOfCake.Application.DishFeature.Services;

public interface IDishService : ICreateAndUpdateService<DishDto, DishCreateDto, DishUpdateDto>
{
    /// <summary>
    /// For a search box: the user's own dishes and all public ones with this text in their name, the best matches first.
    /// Not more than ten.
    /// </summary>
    /// <param name="includePrivate">Also finds the private dishes of others. Only for administrators, who have to ask for it.</param>
    Task<Result<IReadOnlyCollection<DishDto>>> SearchAsync(string? text, bool includePrivate, CancellationToken cancellationToken);
}
