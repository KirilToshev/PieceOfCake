using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CSharpFunctionalExtensions;
using Microsoft.Extensions.Localization;
using PieceOfCake.Client.Api;
using PieceOfCake.Client.Texts;
using PieceOfCake.Contracts.DishFeature;

namespace PieceOfCake.Client.Dishes;

/// <summary>
/// How far a dish is on its way to become public, and the next step. The owner asks for it, and a reviewer decides.
/// </summary>
/// <param name="show">Shows the dish as it is after the owner asked, or took that back.</param>
public partial class DishReviewViewModel(
    ApiClient api, IStringLocalizer<AppTexts> texts, Guid dishId, DishReviewDto review, Action<DishDto> show) : ObservableObject
{
    private readonly string _url = $"api/dishes/{dishId}";

    /// <summary>
    /// Empty for a dish that nobody asked to make public.
    /// </summary>
    public string? Status =>
        review.RequestedAt is { } requestedAt ? texts["WaitsForApprovalSince", Day(requestedAt)]
        : review.ReviewedAt is not { } reviewedAt ? null
        : (review.RejectionReason, review.Reviewer) switch
        {
            (null, null) => texts["ApprovedOn", Day(reviewedAt)],
            (null, { Name: var name }) => texts["ApprovedOnBy", Day(reviewedAt), name],
            (_, null) => texts["RejectedOn", Day(reviewedAt)],
            (_, { Name: var name }) => texts["RejectedOnBy", Day(reviewedAt), name]
        };

    /// <summary>
    /// Why the dish was rejected.
    /// </summary>
    public string? RejectionReason => review.RejectionReason;

    /// <summary>
    /// Whose private dish it is. Only reviewers get to know that.
    /// </summary>
    public string? Owner => review.Owner is { } owner ? texts["Owner", owner.Name] : null;

    /// <summary>
    /// There is nothing to read or to do, such as for a starting dish.
    /// </summary>
    public bool IsEmpty => Status is null && !CanAsk && !CanReject;

    /// <summary>
    /// What the next step does.
    /// </summary>
    public string? Help =>
        CanApprove ? texts["ApproveHelp"]
        : CanAsk ? texts["AskForApprovalHelp"]
        : RejectionReason is not null ? texts["RejectedHelp"]
        : null;

    public bool CanAsk => review.CanAsk;
    public bool CanWithdraw => review.CanWithdraw;
    public bool CanApprove => review.CanApprove;
    public bool CanReject => review.CanReject;

    /// <summary>
    /// For a dish that is public already, rejecting takes back the approval.
    /// </summary>
    public string RejectLabel => texts[CanApprove ? "Reject" : "TakeBackApproval"];

    /// <summary>
    /// The reviewer said no, and still has to write why.
    /// </summary>
    [ObservableProperty]
    public partial bool IsRejecting { get; private set; }

    [ObservableProperty]
    public partial string NewRejectionReason { get; set; } = "";

    [ObservableProperty]
    public partial string? Error { get; private set; }

    /// <summary>
    /// The reviewer is done with this dish, and may not even see it anymore.
    /// </summary>
    [ObservableProperty]
    public partial bool IsReviewed { get; private set; }

    /// <summary>
    /// Whether the product becomes public together with the dish.
    /// </summary>
    public bool IsNewProduct(Guid productId) => review.NewProductIds.Contains(productId);

    [RelayCommand]
    private async Task AskAsync() => Show(await api.PostAsync<DishDto>($"{_url}/approval-request", new { }));

    [RelayCommand]
    private async Task WithdrawAsync() => Show(await api.DeleteAsync<DishDto>($"{_url}/approval-request"));

    [RelayCommand]
    private async Task ApproveAsync() => Finish(await api.PostAsync($"{_url}/approve", new DishApproveDto(review.RequestedAt)));

    [RelayCommand]
    private void StartRejecting() => (IsRejecting, Error) = (true, null);

    [RelayCommand]
    private void CancelRejecting() => (IsRejecting, Error) = (false, null);

    [RelayCommand]
    private async Task RejectAsync() =>
        Finish(await api.PostAsync($"{_url}/reject", new DishRejectDto(NewRejectionReason.Trim(), review.RequestedAt)));

    private void Show(Result<DishDto, ApiError> result)
    {
        Error = result.IsFailure ? texts.ExplainDishError(result.Error) : null;
        if (result.IsSuccess)
            show(result.Value);
    }

    private void Finish(UnitResult<ApiError> result)
    {
        Error = result.IsFailure ? texts.ExplainDishError(result.Error) : null;
        IsReviewed = result.IsSuccess;
    }

    internal static string Day(DateTimeOffset time) => time.ToLocalTime().ToString("d MMM yyyy", CultureInfo.CurrentCulture);
}
