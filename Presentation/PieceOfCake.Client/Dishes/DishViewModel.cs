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

    [RelayCommand]
    private async Task LoadAsync(Guid id, CancellationToken cancellationToken)
    {
        (Dish, Error, Deletion) = (null, null, null);
        var url = $"api/dishes/{id}";
        var result = await api.GetAsync<DishDto>(url, cancellationToken);
        if (result.IsFailure)
        {
            Error = texts.ExplainDishError(result.Error);
            return;
        }

        Dish = result.Value;
        Deletion = Dish.CanChange ? new DeleteViewModel(api, url, texts.ExplainDishError) : null;
    }
}
