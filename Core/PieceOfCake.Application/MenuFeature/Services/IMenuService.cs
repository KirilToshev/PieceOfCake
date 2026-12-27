using CSharpFunctionalExtensions;
using PieceOfCake.Application.Common.Services;
using PieceOfCake.Application.MenuFeature.Dtos;

namespace PieceOfCake.Application.MenuFeature.Services;

public interface IMenuService : ICreateAndUpdateService<MenuGetDto, MenuCreateDto, MenuUpdateDto>
{    
    Task<Result<MenuGetDto>> GenerateDishesListAsync (Guid id, CancellationToken cancellationToken);
    Task<Result<MenuGetDto>> AddPersonAsync (Guid id, MenuPersonAddDto dto, CancellationToken cancellationToken);
    Task<Result> RemovePersonAsync (Guid id, ushort place, CancellationToken cancellationToken);
    Task<IReadOnlyCollection<MenuMealsGetDto>> GetMyMealsAsync (DateOnly date, CancellationToken cancellationToken);
}
