using CSharpFunctionalExtensions;
using PieceOfCake.Application.Common.Services;
using PieceOfCake.Contracts.Common;
using PieceOfCake.Contracts.DishFeature;

namespace PieceOfCake.Application.DishFeature.Services;

public interface IDishService : ICreateAndUpdateService<DishDto, DishCreateDto, DishUpdateDto>
{
    /// <summary>
    /// All public dishes, or the user's own private ones.
    /// </summary>
    /// <param name="includePrivate">
    /// A search in the private dishes also finds those of others, after the user's own. Only for administrators, who have to ask for it.
    /// Without a text it changes nothing, so their own dishes don't get lost.
    /// </param>
    Task<Result<PageDto<DishDto>>> GetPageAsync(PageQueryDto query, bool isPrivate, bool includePrivate, CancellationToken cancellationToken);

    /// <summary>
    /// For a search box: the user's own dishes and all public ones with this text in their name, the best matches first.
    /// Not more than ten.
    /// </summary>
    /// <param name="includePrivate">Also finds the private dishes of others. Only for administrators, who have to ask for it.</param>
    Task<Result<IReadOnlyCollection<DishDto>>> SearchAsync(string? text, bool includePrivate, CancellationToken cancellationToken);

    /// <summary>
    /// All dishes that wait for approval, the one that waits longest first. Only for reviewers, which the Web API checks.
    /// </summary>
    Task<IReadOnlyCollection<DishDto>> GetAwaitingApprovalAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Asks the reviewers to make a private dish public. Only for its owner and administrators.
    /// </summary>
    Task<Result<DishDto>> AskForApprovalAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>
    /// Takes back <see cref="AskForApprovalAsync"/>.
    /// </summary>
    Task<Result<DishDto>> WithdrawFromApprovalAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>
    /// Makes a dish and its products public. Only for reviewers, which the Web API checks.
    /// </summary>
    Task<Result> ApproveAsync(Guid id, DishApproveDto approveDto, CancellationToken cancellationToken);

    /// <summary>
    /// Refuses a dish that waits for approval, or makes a public one private again. Only for reviewers, which the Web API checks.
    /// </summary>
    Task<Result> RejectAsync(Guid id, DishRejectDto rejectDto, CancellationToken cancellationToken);
}
