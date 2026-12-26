using CSharpFunctionalExtensions;
using PieceOfCake.Application.Common.Services;
using PieceOfCake.Application.MenuFeature.Dtos;

namespace PieceOfCake.Application.MenuFeature.Services;

public interface IMenuService : ICreateAndUpdateService<MenuGetDto, MenuCreateDto, MenuUpdateDto>
{    
    Task<Result<MenuGetDto>> GenerateDishesListAsync (Guid id, CancellationToken cancellationToken);
    Task<Result<MenuGetDto>> LinkPersonAsync (Guid id, ushort place, MenuPersonUpdateDto dto, CancellationToken cancellationToken);
    Task<Result> UnlinkPersonAsync (Guid id, ushort place, CancellationToken cancellationToken);
}
