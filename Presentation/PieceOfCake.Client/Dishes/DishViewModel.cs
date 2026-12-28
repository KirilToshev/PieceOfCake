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

    /// <summary>
    /// Deleting can't be undone, so the page asks first.
    /// </summary>
    [ObservableProperty]
    public partial bool IsConfirmingDelete { get; private set; }

    [ObservableProperty]
    public partial string? DeleteError { get; private set; }

    [ObservableProperty]
    public partial bool IsDeleted { get; private set; }

    [RelayCommand]
    private async Task LoadAsync(Guid id, CancellationToken cancellationToken)
    {
        (Dish, Error) = (null, null);
        (IsConfirmingDelete, DeleteError, IsDeleted) = (false, null, false);
        var result = await api.GetAsync<DishDto>($"api/dishes/{id}", cancellationToken);
        if (result.IsSuccess)
            Dish = result.Value;
        else
            Error = texts.ExplainDishError(result.Error);
    }

    [RelayCommand]
    private void AskToDelete() => (IsConfirmingDelete, DeleteError) = (true, null);

    [RelayCommand]
    private void CancelDelete() => IsConfirmingDelete = false;

    [RelayCommand]
    private async Task DeleteAsync()
    {
        if (Dish is null || !IsConfirmingDelete)
            return;

        var result = await api.DeleteAsync($"api/dishes/{Dish.Id}");
        if (result.IsSuccess)
            IsDeleted = true;
        else
            (IsConfirmingDelete, DeleteError) = (false, texts.ExplainDishError(result.Error));
    }
}
