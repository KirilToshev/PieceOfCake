using CSharpFunctionalExtensions;
using PieceOfCake.Core.Common;
using PieceOfCake.Core.Common.Resources;

namespace PieceOfCake.Core.DishFeature.ValueObjects;

/// <summary>
/// How far a dish is on its way to become public: the request, and then what the reviewer decided.
/// Empty for a draft, and for the starting dishes, because nobody reviewed those.
/// </summary>
/// <remarks>
/// Every dish has one, which only the dish itself changes, together with its state.
/// </remarks>
public class DishReview
{
    internal DishReview ()
    {
    }

    /// <summary>
    /// Since when the dish waits for approval. Empty when it doesn't.
    /// </summary>
    public DateTimeOffset? RequestedAt { get; private set; }

    /// <summary>
    /// When someone approved or rejected the dish. Which of the two it was is in the state of the dish.
    /// </summary>
    public DateTimeOffset? ReviewedAt { get; private set; }

    /// <summary>
    /// Also empty when the reviewer deleted their account.
    /// </summary>
    public Guid? ReviewerId { get; private set; }

    /// <summary>
    /// Why the dish was rejected, for its owner.
    /// </summary>
    public string? RejectionReason { get; private set; }

    public bool IsWaiting => RequestedAt is not null;

    /// <summary>
    /// Asking twice keeps the place in the queue.
    /// </summary>
    internal void Request (DateTimeOffset now) => RequestedAt ??= now;

    internal void Approve (Guid reviewerId, DateTimeOffset now) => Finish(reviewerId, now, rejectionReason: null);

    internal Result Reject (Guid reviewerId, string? reason, DateTimeOffset now, IResources resources)
    {
        reason = reason?.Trim();
        if (string.IsNullOrEmpty(reason))
            return Result.Failure(resources.UserErrors.RejectionReasonIsMandatory);

        if (reason.Length > Constants.ONE_THOUSAND)
            return Result.Failure(resources.GenereteSentence(x => x.UserErrors.RejectionReasonExceedsMaxLength, x => $"{Constants.ONE_THOUSAND}"));

        Finish(reviewerId, now, reason);
        return Result.Success();
    }

    internal void Clear () => Finish(reviewerId: null, reviewedAt: null, rejectionReason: null);

    /// <summary>
    /// For when the reviewer deletes their account. The rest of the review stays.
    /// </summary>
    public void RemoveReviewer () => ReviewerId = null;

    private void Finish (Guid? reviewerId, DateTimeOffset? reviewedAt, string? rejectionReason) =>
        (RequestedAt, ReviewerId, ReviewedAt, RejectionReason) = (null, reviewerId, reviewedAt, rejectionReason);
}
