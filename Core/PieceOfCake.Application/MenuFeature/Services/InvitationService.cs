using CSharpFunctionalExtensions;
using PieceOfCake.Application.Common.Services;
using PieceOfCake.Application.MenuFeature.Dtos.Mapping;
using PieceOfCake.Contracts.AccountFeature;
using PieceOfCake.Contracts.MenuFeature;
using PieceOfCake.Core.Common.Persistence;
using PieceOfCake.Core.Common.Resources;
using PieceOfCake.Core.MenuFeature.Entities;
using PieceOfCake.Core.MenuFeature.Specifications;

namespace PieceOfCake.Application.MenuFeature.Services;

/// <remarks>
/// Whoever has the code may see whose menu it is, and take the place. So there is no check of the owner here.
/// </remarks>
public class InvitationService (IResources resources, IUnitOfWork unitOfWork, ICurrentUser currentUser) : IInvitationService
{
    public async Task<Result<InvitationGetDto>> GetAsync (string code, CancellationToken cancellationToken)
    {
        var menu = await FindMenuAsync(code, cancellationToken);
        if (menu?.FindInvitation(code, DateTimeOffset.UtcNow) is not { } invitation)
            return Result.Failure<InvitationGetDto>(NotFound);

        return new InvitationGetDto
        {
            Menu = menu.MapToTitleDto(await GetOwnerAsync(menu, cancellationToken)),
            PersonName = menu.People.FirstOrDefault(x => x.Place == invitation.Place)?.Name?.Value,
            IsInMenu = menu.People.Any(x => x.UserId == currentUser.Id)
        };
    }

    public async Task<Result> AcceptAsync (string code, CancellationToken cancellationToken)
    {
        if (await FindMenuAsync(code, cancellationToken) is not { } menu)
            return Result.Failure(NotFound);

        return await menu.AcceptInvitation(code, currentUser.Id, DateTimeOffset.UtcNow, resources)
            .Tap(async _ =>
            {
                unitOfWork.MenuRepository.Update(menu);
                await unitOfWork.SaveAsync(cancellationToken);
            });
    }

    private string NotFound => resources.GenereteSentence(x => x.UserErrors.InvitationNotFound);

    private Task<Menu?> FindMenuAsync (string code, CancellationToken cancellationToken) =>
        unitOfWork.MenuRepository.FirstOrDefaultAsync(new MenuWithInvitationSpecification(code), cancellationToken);

    private async Task<UserNameDto?> GetOwnerAsync (Menu menu, CancellationToken cancellationToken)
    {
        if (menu.OwnerId is not { } ownerId)
            return null;

        var names = await unitOfWork.UserRepository.GetNamesAsync([ownerId], cancellationToken);
        return new UserNameDto(ownerId, names[ownerId]);
    }
}
