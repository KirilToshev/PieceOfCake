using CSharpFunctionalExtensions;
using PieceOfCake.Application.Common.Services;
using PieceOfCake.Contracts.MenuFeature;

namespace PieceOfCake.Application.MenuFeature.Services;

public interface IMenuService : ICreateAndUpdateService<MenuGetDto, MenuCreateDto, MenuUpdateDto>
{    
    Task<Result<MenuGetDto>> GenerateDishesListAsync (Guid id, CancellationToken cancellationToken);
    Task<Result<CalendarItemDto[]>> ShuffleCalendarAsync (Guid id, CalendarShuffleDto dto, CancellationToken cancellationToken);
    Task<Result<MenuGetDto>> UpdateCalendarAsync (Guid id, CalendarUpdateDto dto, CancellationToken cancellationToken);
    Task<Result<MenuGetDto>> AddPersonAsync (Guid id, MenuPersonAddDto dto, CancellationToken cancellationToken);
    Task<Result> RemovePersonAsync (Guid id, ushort place, CancellationToken cancellationToken);
    Task<Result<MenuInvitationCreatedDto>> InviteAsync (Guid id, ushort place, CancellationToken cancellationToken);
    Task<Result> CancelInvitationAsync (Guid id, ushort place, CancellationToken cancellationToken);
    Task<IReadOnlyCollection<MenuMealsGetDto>> GetMyMealsAsync (DateOnly date, CancellationToken cancellationToken);
}
