using CSharpFunctionalExtensions;
using PieceOfCake.Contracts.MenuFeature;

namespace PieceOfCake.Application.MenuFeature.Services;

/// <summary>
/// For the person who got the link. <see cref="IMenuService"/> has the part of the owner.
/// </summary>
public interface IInvitationService
{
    Task<Result<InvitationGetDto>> GetAsync (string code, CancellationToken cancellationToken);
    Task<Result> AcceptAsync (string code, CancellationToken cancellationToken);
}
