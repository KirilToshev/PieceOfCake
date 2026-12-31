using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Localization;
using PieceOfCake.Client.Api;
using PieceOfCake.Client.Common;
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

    public ObservableCollection<IngredientViewModel> Ingredients { get; } = [];

    public PictureListViewModel Pictures { get; } = new(api, texts);

    /// <summary>
    /// Why there is no form to fill in.
    /// </summary>
    [ObservableProperty]
    public partial string? Error { get; private set; }

    /// <summary>
    /// What saving a change does to the approval of the dish, or why it was rejected.
    /// </summary>
    [ObservableProperty]
    public partial string? ReviewNotice { get; private set; }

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

        var (measureUnits, mealTypes) = (await loadMeasureUnits, await loadMealTypes);
        if (measureUnits.IsFailure || mealTypes.IsFailure)
        {
            Error = (measureUnits.IsFailure ? measureUnits.Error : mealTypes.Error).Text;
            return;
        }

        MeasureUnits = [.. measureUnits.Value.OrderBy(x => x.Name, StringComparer.CurrentCulture)];
        MealTypes = [.. mealTypes.Value.Select(x => new MealTypeChoice(x.Id, x.Name)
        {
            IsChosen = dish?.MealOfTheDayTypes.Any(chosen => chosen.Id == x.Id) ?? false
        })];

        (Name, Description, Servings) = (dish?.Name ?? "", dish?.Description ?? "", dish?.ServingSize);
        ReviewNotice = dish?.Review switch
        {
            { RejectionReason: { } reason } => texts["RejectedBecause", reason],
            { EndsWithChange: true, RequestedAt: not null } => texts["ChangeEndsRequest"],
            { EndsWithChange: true } => texts["ChangeEndsApproval"],
            _ => null
        };
        Pictures.Show(dish?.PictureIds ?? []);
        Ingredients.Clear();
        foreach (var ingredient in dish?.Ingredients ?? [])
        {
            var row = new IngredientViewModel(api, id)
            {
                Quantity = ingredient.Quantity,
                MeasureUnitId = ingredient.MeasureUnit.Id
            };
            row.Choose(ingredient.Product);
            Ingredients.Add(row);
        }
        if (Ingredients.Count == 0)
            AddIngredient();
    }

    [RelayCommand]
    private void AddIngredient() => Ingredients.Add(new IngredientViewModel(api, _id));

    [RelayCommand]
    private void RemoveIngredient(IngredientViewModel ingredient) => Ingredients.Remove(ingredient);

    [RelayCommand]
    private async Task SaveAsync()
    {
        // People can save before a search is finished.
        await Task.WhenAll(Ingredients.Select(x => x.FindProductAsync()));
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
                ProductId = x.Product?.Id,
                ProductName = x.Product is null ? x.ProductName.Trim() : null,
                Quantity = x.Quantity!.Value,
                MeasureUnitId = x.MeasureUnitId!.Value
            })],
            PictureIds = [.. Pictures.Ids]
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
        if (Pictures.IsUploading)
            return texts["UploadingPictures"];

        if (Ingredients.FirstOrDefault(x => x.SearchError is not null) is { } failed)
            return failed.SearchError;

        if (Ingredients.FirstOrDefault(x => x.IsProductUnknown) is { } unknown)
            return texts["ProductUnknown", unknown.ProductName.Trim()];

        return Ingredients.All(x => x.IsEmpty || x.IsComplete) ? null : texts["IngredientIncomplete"].Value;
    }
}
