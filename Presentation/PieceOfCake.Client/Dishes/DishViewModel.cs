using System.Net;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Localization;
using PieceOfCake.Client.Api;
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

    [RelayCommand]
    private async Task LoadAsync(Guid id, CancellationToken cancellationToken)
    {
        (Dish, Error) = (null, null);
        var result = await api.GetAsync<DishDto>($"api/dishes/{id}", cancellationToken);
        if (result.IsSuccess)
            Dish = result.Value;
        else
            // The text of the API is about ids, which people don't know.
            Error = result.Error.Status == HttpStatusCode.NotFound ? texts["DishNotFound"] : result.Error.Text;
    }
}
