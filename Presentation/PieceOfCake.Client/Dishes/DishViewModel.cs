using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Localization;
using PieceOfCake.Client.Api;
using PieceOfCake.Client.Common;
using PieceOfCake.Client.Texts;
using PieceOfCake.Contracts.DishFeature;

namespace PieceOfCake.Client.Dishes;

/// <summary>
/// One dish with its recipe.
/// </summary>
public partial class DishViewModel(ApiClient api, IStringLocalizer<AppTexts> texts) : ObservableObject
{
    [ObservableProperty]
    public partial DishDto? Dish { get; private set; }

    [ObservableProperty]
    public partial string? Error { get; private set; }

    /// <summary>
    /// Empty when the user may not change the dish.
    /// </summary>
    [ObservableProperty]
    public partial DeleteViewModel? Deletion { get; private set; }

    /// <summary>
    /// Empty for everyone who has nothing to do with it.
    /// </summary>
    [ObservableProperty]
    public partial DishReviewViewModel? Review { get; private set; }

    [RelayCommand]
    private async Task LoadAsync(Guid id, CancellationToken cancellationToken)
    {
        (Dish, Error, Deletion, Review) = (null, null, null, null);
        var result = await api.GetAsync<DishDto>($"api/dishes/{id}", cancellationToken);
        if (result.IsFailure)
        {
            Error = texts.ExplainDishError(result.Error);
            return;
        }

        Show(result.Value);
    }

    private void Show(DishDto dish)
    {
        Dish = dish;
        Deletion = dish.CanChange ? new DeleteViewModel(api, $"api/dishes/{dish.Id}", texts.ExplainDishError) : null;
        var review = dish.Review is null ? null : new DishReviewViewModel(api, texts, dish.Id, dish.Review, Show);
        Review = review is { IsEmpty: false } ? review : null;
    }
}
