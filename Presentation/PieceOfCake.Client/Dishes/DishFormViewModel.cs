using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Localization;
using PieceOfCake.Client.Api;
using PieceOfCake.Client.Texts;
using PieceOfCake.Contracts.DishFeature;
using PieceOfCake.Contracts.IngredientFeature;

namespace PieceOfCake.Client.Dishes;

/// <summary>
/// Adds a new dish or changes one. The API checks the rules for a dish, so here are only the checks it can't do.
/// </summary>
public partial class DishFormViewModel(ApiClient api, IStringLocalizer<AppTexts> texts) : ObservableObject
{
    private Guid? _id;

    [ObservableProperty]
    public partial string Name { get; set; } = "";

    [ObservableProperty]
    public partial string Description { get; set; } = "";

    [ObservableProperty]
    public partial int? Servings { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<MealTypeChoice> MealTypes { get; private set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<MeasureUnitGetDto> MeasureUnits { get; private set; } = [];

    public ObservableCollection<ProductGetDto> Products { get; } = [];

    public ObservableCollection<IngredientViewModel> Ingredients { get; } = [];

    /// <summary>
    /// Why there is no form to fill in.
    /// </summary>
    [ObservableProperty]
    public partial string? Error { get; private set; }

    [ObservableProperty]
    public partial string? SaveError { get; private set; }

    /// <summary>
    /// The dish to show next, once it is saved.
    /// </summary>
    [ObservableProperty]
    public partial Guid? SavedId { get; private set; }

    /// <param name="id">Empty for a new dish.</param>
    [RelayCommand]
    private async Task LoadAsync(Guid? id, CancellationToken cancellationToken)
    {
        (_id, Error, SaveError, SavedId) = (id, null, null, null);

        // All at once, because each one takes a trip to the server.
        var loadProducts = api.GetAsync<ProductGetDto[]>("api/products", cancellationToken);
        var loadMeasureUnits = api.GetAsync<MeasureUnitGetDto[]>("api/measure-units", cancellationToken);
        var loadMealTypes = api.GetAsync<MealOfTheDayTypeDto[]>("api/meal-of-the-day-types", cancellationToken);
        var loadDish = id is null ? null : api.GetAsync<DishDto>($"api/dishes/{id}", cancellationToken);

        DishDto? dish = null;
        if (loadDish is not null)
        {
            var result = await loadDish;
            if (result.IsFailure)
            {
                Error = texts.ExplainDishError(result.Error);
                return;
            }

            dish = result.Value;
            if (!dish.CanChange)
            {
                Error = texts["NotYourDish"];
                return;
            }
        }

        var (products, measureUnits, mealTypes) = (await loadProducts, await loadMeasureUnits, await loadMealTypes);
        if (products.IsFailure || measureUnits.IsFailure || mealTypes.IsFailure)
        {
            Error = (products.IsFailure ? products.Error : measureUnits.IsFailure ? measureUnits.Error : mealTypes.Error).Text;
            return;
        }

        Products.Clear();
        foreach (var product in products.Value.OrderBy(x => x.Name, StringComparer.CurrentCulture))
            Products.Add(product);
        MeasureUnits = [.. measureUnits.Value.OrderBy(x => x.Name, StringComparer.CurrentCulture)];
        MealTypes = [.. mealTypes.Value.OrderBy(x => x.Name, StringComparer.CurrentCulture).Select(x => new MealTypeChoice(x.Id, x.Name)
        {
            IsChosen = dish?.MealOfTheDayTypes.Any(chosen => chosen.Id == x.Id) ?? false
        })];

        (Name, Description, Servings) = (dish?.Name ?? "", dish?.Description ?? "", dish?.ServingSize);
        Ingredients.Clear();
        foreach (var ingredient in dish?.Ingredients ?? [])
            Ingredients.Add(new IngredientViewModel(Products)
            {
                ProductName = ingredient.Product.Name,
                Quantity = ingredient.Quantity,
                MeasureUnitId = ingredient.MeasureUnit.Id
            });
        if (Ingredients.Count == 0)
            AddIngredient();
    }

    [RelayCommand]
    private void AddIngredient() => Ingredients.Add(new IngredientViewModel(Products));

    [RelayCommand]
    private void RemoveIngredient(IngredientViewModel ingredient) => Ingredients.Remove(ingredient);

    /// <summary>
    /// Adds the unknown product of this row to the library. Only when people ask for it, so a typo doesn't become a product.
    /// </summary>
    [RelayCommand]
    private async Task AddProductAsync(IngredientViewModel ingredient)
    {
        SaveError = null;
        var result = await api.PostAsync<ProductGetDto>("api/products", new ProductCreateDto { Name = ingredient.ProductName.Trim() });
        if (result.IsFailure)
        {
            SaveError = result.Error.Text;
            return;
        }

        Products.Add(result.Value);
        foreach (var row in Ingredients)
            row.RefreshProduct();
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        SaveError = FindMistake();
        if (SaveError is not null)
            return;

        var dish = new DishUpdateDto
        {
            Id = _id ?? Guid.Empty, // The API ignores it for a new dish.
            Name = Name.Trim(),
            Description = Description.Trim(),
            // The API explains when these limits are too few or too many.
            ServingSize = (byte)Math.Clamp(Servings ?? 0, byte.MinValue, byte.MaxValue),
            MealOfTheDayTypeIds = [.. MealTypes.Where(x => x.IsChosen).Select(x => x.Id)],
            IngredientsDtos = [.. Ingredients.Where(x => x.IsComplete).Select(x => new IngredientCreateDto
            {
                ProductId = x.Product!.Id,
                Quantity = x.Quantity!.Value,
                MeasureUnitId = x.MeasureUnitId!.Value
            })]
        };
        var result = _id is null
            ? await api.PostAsync<DishDto>("api/dishes", dish)
            : await api.PutAsync<DishDto>($"api/dishes/{_id}", dish);
        if (result.IsSuccess)
            SavedId = result.Value.Id;
        else
            SaveError = texts.ExplainDishError(result.Error);
    }

    private string? FindMistake()
    {
        if (Ingredients.FirstOrDefault(x => x.IsProductUnknown) is { } unknown)
            return texts["ProductUnknown", unknown.ProductName.Trim()];

        return Ingredients.All(x => x.IsEmpty || x.IsComplete) ? null : texts["IngredientIncomplete"].Value;
    }
}
