using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Localization;
using PieceOfCake.Client.Api;
using PieceOfCake.Client.Texts;
using PieceOfCake.Contracts.DishFeature;

namespace PieceOfCake.Client.Dishes;

/// <summary>
/// The dishes that wait for approval, the one that waits longest first.
/// </summary>
public partial class ReviewListViewModel(ApiClient api, IStringLocalizer<AppTexts> texts) : ObservableObject
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Hint))]
    public partial IReadOnlyList<DishToReview> Dishes { get; private set; } = [];

    [ObservableProperty]
    public partial string? Error { get; private set; }

    public string? Hint => Dishes.Count > 0 ? null : texts["NoDishesToReview"];

    [RelayCommand]
    private async Task LoadAsync(CancellationToken cancellationToken)
    {
        var result = await api.GetAsync<DishDto[]>("api/dishes/awaiting-approval", cancellationToken);
        Error = result.IsFailure ? result.Error.Text : null;
        if (result.IsSuccess)
            Dishes = [.. result.Value.Select(x => new DishToReview(
                x.Id,
                x.Name,
                texts["WaitsForApprovalSince", DishReviewViewModel.Day(x.Review!.RequestedAt!.Value)],
                x.Review.Owner is { } owner ? texts["Owner", owner.Name] : texts["NoOwner"],
                x.PictureIds))];
    }
}

/// <param name="Status">Since when the dish waits.</param>
public record DishToReview(Guid Id, string Name, string Status, string Owner, IReadOnlyList<Guid> PictureIds);
