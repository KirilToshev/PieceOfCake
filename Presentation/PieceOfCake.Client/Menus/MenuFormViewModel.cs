using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Localization;
using PieceOfCake.Client.Accounts;
using PieceOfCake.Client.Api;
using PieceOfCake.Client.Common;
using PieceOfCake.Client.Texts;
using PieceOfCake.Contracts.DishFeature;
using PieceOfCake.Contracts.MenuFeature;

namespace PieceOfCake.Client.Menus;

/// <summary>
/// Adds a new menu or changes one. The API checks the rules for a menu, so here are only the checks it can't do.
/// The page of the menu is for choosing who eats from it.
/// </summary>
public partial class MenuFormViewModel(ApiClient api, Session session, IStringLocalizer<AppTexts> texts) : ObservableObject
{
    /// <summary>
    /// As it is now, before saving. Empty for a new menu.
    /// </summary>
    private MenuGetDto? _menu;

    [ObservableProperty]
    public partial string Name { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(WillEmptyCalendar))]
    public partial DateOnly? StartDate { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(WillEmptyCalendar))]
    public partial DateOnly? EndDate { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(WillEmptyCalendar))]
    public partial int? NumberOfPeople { get; set; }

    /// <summary>
    /// Whether the user gets the first place. Only for a new menu.
    /// </summary>
    [ObservableProperty]
    public partial bool IsUserEating { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<MealTypeChoice> MealTypes { get; private set; } = [];

    /// <summary>
    /// Why there is no form to fill in.
    /// </summary>
    [ObservableProperty]
    public partial string? Error { get; private set; }

    [ObservableProperty]
    public partial string? SaveError { get; private set; }

    /// <summary>
    /// The menu to show next, once it is saved.
    /// </summary>
    [ObservableProperty]
    public partial Guid? SavedId { get; private set; }

    /// <summary>
    /// The dishes no longer fit after these changes, so the API removes them. A new name changes nothing.
    /// </summary>
    public bool WillEmptyCalendar =>
        _menu is not null && _menu.CalendarItems.Any()
        && ((StartDate, EndDate, NumberOfPeople) != (_menu.StartDate, _menu.EndDate, _menu.NumberOfPeople)
            || !ChosenMealTypes.ToHashSet().SetEquals(_menu.MealOfTheDayTypes.Select(x => x.Id)));

    private IEnumerable<Guid> ChosenMealTypes => MealTypes.Where(x => x.IsChosen).Select(x => x.Id);

    /// <param name="id">Empty for a new menu.</param>
    [RelayCommand]
    private async Task LoadAsync(Guid? id, CancellationToken cancellationToken)
    {
        (_menu, Error, SaveError, SavedId) = (null, null, null, null);

        // Both at once, because each one takes a trip to the server.
        var loadMealTypes = api.GetAsync<MealOfTheDayTypeDto[]>("api/meal-of-the-day-types", cancellationToken);
        var loadMenu = id is null ? null : api.GetAsync<MenuGetDto>($"api/menus/{id}", cancellationToken);

        MenuGetDto? menu = null;
        if (loadMenu is not null)
        {
            var result = await loadMenu;
            if (result.IsFailure)
            {
                Error = texts.ExplainMenuError(result.Error);
                return;
            }

            menu = result.Value;
            if (!menu.CanChange)
            {
                Error = texts["NotYourMenu"];
                return;
            }
        }

        var mealTypes = await loadMealTypes;
        if (mealTypes.IsFailure)
        {
            Error = mealTypes.Error.Text;
            return;
        }

        // A new menu is for a week.
        var today = DateOnly.FromDateTime(DateTime.Now);
        (Name, StartDate, EndDate) = (menu?.Name ?? "", menu?.StartDate ?? today, menu?.EndDate ?? today.AddDays(6));
        (NumberOfPeople, IsUserEating) = (menu?.NumberOfPeople ?? 1, menu is null);
        MealTypes = [.. mealTypes.Value.Select(x => new MealTypeChoice(x.Id, x.Name)
        {
            IsChosen = menu?.MealOfTheDayTypes.Any(chosen => chosen.Id == x.Id) ?? false
        })];
        _menu = menu;
        foreach (var mealType in MealTypes)
            mealType.PropertyChanged += (_, _) => OnPropertyChanged(nameof(WillEmptyCalendar));
        OnPropertyChanged(nameof(WillEmptyCalendar));
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        SaveError = null;
        if (StartDate is not { } startDate || EndDate is not { } endDate)
        {
            SaveError = texts["PeriodIncomplete"];
            return;
        }

        // The API explains when these numbers are too low or too high.
        var numberOfPeople = (ushort)Math.Clamp(NumberOfPeople ?? 0, ushort.MinValue, ushort.MaxValue);
        var (start, end) = (startDate.ToDateTime(TimeOnly.MinValue), endDate.ToDateTime(TimeOnly.MinValue));
        var result = _menu is null
            ? await api.PostAsync<MenuGetDto>("api/menus", new MenuCreateDto
            {
                Name = Name.Trim(),
                StartDate = start,
                EndDate = end,
                NumberOfPeople = numberOfPeople,
                People = IsUserEating ? [new MenuPersonCreateDto(session.User?.Id)] : [],
                MealOfTheDayTypes = [.. ChosenMealTypes]
            })
            : await api.PutAsync<MenuGetDto>($"api/menus/{_menu.Id}", new MenuUpdateDto
            {
                Id = _menu.Id,
                Name = Name.Trim(),
                StartDate = start,
                EndDate = end,
                NumberOfPeople = numberOfPeople,
                MealOfTheDayTypes = [.. ChosenMealTypes]
            });
        if (result.IsSuccess)
            SavedId = result.Value.Id;
        else
            SaveError = texts.ExplainMenuError(result.Error);
    }
}
