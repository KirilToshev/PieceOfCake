using PieceOfCake.Contracts.AccountFeature;

namespace PieceOfCake.Contracts.DishFeature;

/// <summary>
/// How far a dish is on its way to become public, and what the user who asked may do about it.
/// </summary>
public record DishReviewDto
{
    /// <summary>
    /// Since when the dish waits for approval. Empty when it doesn't.
    /// </summary>
    public DateTimeOffset? RequestedAt { get; init; }

    /// <summary>
    /// When someone approved or rejected the dish.
    /// </summary>
    public DateTimeOffset? ReviewedAt { get; init; }

    /// <summary>
    /// Only for a rejected dish.
    /// </summary>
    public string? RejectionReason { get; init; }

    /// <summary>
    /// Only reviewers see who it was. Empty when that user deleted the account.
    /// </summary>
    public UserNameDto? Reviewer { get; init; }

    /// <summary>
    /// Whose private dish it is, only for reviewers.
    /// </summary>
    public UserNameDto? Owner { get; init; }

    /// <summary>
    /// The products that become public together with the dish. Only for whoever can approve it.
    /// </summary>
    public IReadOnlyCollection<Guid> NewProductIds { get; init; } = [];

    public bool CanAsk { get; init; }
    public bool CanWithdraw { get; init; }
    public bool CanApprove { get; init; }
    public bool CanReject { get; init; }

    /// <summary>
    /// Another recipe or a new picture by this user makes the dish a private draft, so someone has to ask for approval again.
    /// </summary>
    public bool EndsWithChange { get; init; }
}
