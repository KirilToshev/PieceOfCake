using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Localization;
using PieceOfCake.Client.Accounts;
using PieceOfCake.Client.Api;
using PieceOfCake.Client.Texts;
using PieceOfCake.Contracts.DishFeature;

namespace PieceOfCake.Client.NamedItems;

/// <summary>
/// The meal types, for who may change them. They have an order that people choose, so this is always the whole list.
/// People search and add with the same text, so they see what is already there before they add it again.
/// </summary>
public partial class MealTypeListViewModel(ApiClient api, Session session, IStringLocalizer<AppTexts> texts) : ObservableObject
{
    private const string Url = "api/meal-of-the-day-types";

    private readonly List<NamedItemViewModel> _allItems = [];

    /// <summary>
    /// Only shows the meal types with this text in their name.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NewName), nameof(CanMove))]
    public partial string Search { get; set; } = "";

    /// <summary>
    /// One with a new name keeps its place until the next search. Otherwise it would disappear
    /// for people who searched for a typo and corrected it.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NewName))]
    public partial IReadOnlyList<NamedItemViewModel> Items { get; private set; } = [];

    /// <summary>
    /// Why there is no list.
    /// </summary>
    [ObservableProperty]
    public partial string? Error { get; private set; }

    /// <summary>
    /// Why the meal type wasn't added or moved.
    /// </summary>
    [ObservableProperty]
    public partial string? ActionError { get; private set; }

    /// <summary>
    /// What was just added, moved or deleted.
    /// </summary>
    [ObservableProperty]
    public partial string? Status { get; private set; }

    /// <summary>
    /// What people can add now. Empty when they typed nothing, or a name that is already there.
    /// </summary>
    public string? NewName => Search.Trim() is { Length: > 0 } name
        && !_allItems.Any(x => x.Name.Equals(name, StringComparison.CurrentCultureIgnoreCase)) ? name : null;

    /// <summary>
    /// Whether the user may move them up and down. Not during a search, because it can hide the ones in between.
    /// </summary>
    public bool CanMove => CanEdit && string.IsNullOrWhiteSpace(Search);

    /// <summary>
    /// One at a time, because each move starts from the order after the previous one.
    /// </summary>
    public bool IsMoving => MoveUpCommand.IsRunning || MoveDownCommand.IsRunning;

    private bool CanEdit => session.User is { CanEdit: true };

    [RelayCommand]
    private async Task LoadAsync(CancellationToken cancellationToken)
    {
        var result = await api.GetAsync<MealOfTheDayTypeDto[]>(Url, cancellationToken);
        Error = result.IsFailure ? result.Error.Text : null;
        if (result.IsFailure)
            return;

        _allItems.Clear();
        _allItems.AddRange(result.Value.Select(NewMealType));
        ShowItems();
    }

    [RelayCommand]
    private async Task AddAsync()
    {
        if (NewName is not { } name)
            return;

        (ActionError, Status) = (null, null);
        var result = await api.PostAsync<MealOfTheDayTypeDto>(Url, new MealOfTheDayTypeCreateDto { Name = name });
        if (result.IsFailure)
        {
            ActionError = result.Error.Text;
            return;
        }

        _allItems.Add(NewMealType(result.Value));
        ShowItems();
        Status = texts["Added", result.Value.Name];
    }

    [RelayCommand]
    private Task MoveUpAsync(NamedItemViewModel item) => MoveAsync(item, -1);

    [RelayCommand]
    private Task MoveDownAsync(NamedItemViewModel item) => MoveAsync(item, 1);

    private async Task MoveAsync(NamedItemViewModel item, int step)
    {
        (ActionError, Status) = (null, null);
        // The first position is 1, and the first index is 0.
        var position = _allItems.IndexOf(item) + 1 + step;
        var result = await api.PutAsync<MealOfTheDayTypeDto[]>($"{Url}/{item.Id}/position", new { position });
        if (result.IsFailure)
        {
            ActionError = item.Explain(result.Error);
            return;
        }

        // The API returns the whole list, so this also shows what others changed in the meantime.
        var items = result.Value.Select(x => _allItems.Find(old => old.Id == x.Id) ?? NewMealType(x)).ToList();
        _allItems.Clear();
        _allItems.AddRange(items);
        ShowItems();
        Status = texts["Moved", item.Name, items.IndexOf(item) + 1, items.Count];
    }

    /// <summary>
    /// Takes a meal type off the list, once it is deleted.
    /// </summary>
    [RelayCommand]
    private void Remove(NamedItemViewModel item)
    {
        _allItems.Remove(item);
        ShowItems();
        (ActionError, Status) = (null, texts["Deleted", item.Name]);
    }

    partial void OnSearchChanged(string value)
    {
        (ActionError, Status) = (null, null);
        ShowItems();
    }

    private void ShowItems() =>
        Items = [.. _allItems.Where(x => x.Name.Contains(Search.Trim(), StringComparison.CurrentCultureIgnoreCase))];

    private NamedItemViewModel NewMealType(MealOfTheDayTypeDto dto) => new(api, texts, $"{Url}/{dto.Id}", dto, CanEdit);
}
