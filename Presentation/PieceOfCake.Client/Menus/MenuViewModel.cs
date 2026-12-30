using System.Net;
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
/// One menu with its calendar: who eats what, and when.
/// </summary>
public partial class MenuViewModel(ApiClient api, Session session, IStringLocalizer<AppTexts> texts) : ObservableObject
{
    [ObservableProperty]
    public partial MenuOverview? Menu { get; private set; }

    [ObservableProperty]
    public partial string? Error { get; private set; }

    /// <summary>
    /// Everyone who eats from the menu, and its free places.
    /// </summary>
    [ObservableProperty]
    public partial string People { get; private set; } = "";

    /// <summary>
    /// The days before today, unless the whole menu is over.
    /// </summary>
    [ObservableProperty]
    public partial IReadOnlyList<MenuDay> EarlierDays { get; private set; } = [];

    /// <summary>
    /// Starts with today. Empty when the menu has no calendar yet.
    /// </summary>
    [ObservableProperty]
    public partial IReadOnlyList<MenuDay> Days { get; private set; } = [];

    /// <summary>
    /// The menu has no calendar yet, and the user may fill it.
    /// </summary>
    [ObservableProperty]
    public partial bool CanFill { get; private set; }

    [ObservableProperty]
    public partial string? FillError { get; private set; }

    /// <summary>
    /// Empty when the user may not change the menu.
    /// </summary>
    [ObservableProperty]
    public partial DeleteViewModel? Deletion { get; private set; }

    /// <summary>
    /// For someone who eats from the menu of someone else. Empty for others.
    /// </summary>
    [ObservableProperty]
    public partial DeleteViewModel? Leaving { get; private set; }

    [RelayCommand]
    private async Task LoadAsync(Guid id, CancellationToken cancellationToken)
    {
        (Menu, Error, FillError, Deletion, Leaving) = (null, null, null, null, null);
        var url = $"api/menus/{id}";
        var result = await api.GetAsync<MenuGetDto>(url, cancellationToken);
        if (result.IsFailure)
        {
            Error = Explain(result.Error);
            return;
        }

        var menu = result.Value;
        Show(menu);
        Deletion = menu.CanChange ? new DeleteViewModel(api, url, Explain) : null;
        var ownPlace = menu.People.FirstOrDefault(IsUser)?.Place;
        Leaving = ownPlace is not null && menu.OwnerEmail != session.User?.Email
            ? new DeleteViewModel(api, $"{url}/people/{ownPlace}", Explain)
            : null;
    }

    /// <summary>
    /// Lets the API choose the dishes.
    /// </summary>
    [RelayCommand]
    private async Task FillAsync()
    {
        if (Menu is not { } menu || !CanFill)
            return;

        FillError = null;
        var result = await api.PostAsync<MenuGetDto>($"api/menus/{menu.Id}/calendar", new { });
        // People can have opened another menu in the meantime.
        if (Menu != menu)
            return;

        if (result.IsSuccess)
            Show(result.Value);
        else
            FillError = Explain(result.Error);
    }

    private void Show(MenuGetDto menu)
    {
        // In the order of the places, because each meal has its dishes in that order too.
        var people = Enumerable.Range(1, menu.NumberOfPeople)
            .Select(place => NameOf(place, menu.People.FirstOrDefault(x => x.Place == place))).ToList();
        var today = DateOnly.FromDateTime(DateTime.Now);
        var days = menu.CalendarItems.Select(x => ToDay(x, people, today)).ToList();
        var earlier = days.Where(x => x.Date < today).ToList();

        Menu = MenuOverview.Create(menu, session);
        People = string.Join(", ", people);
        (EarlierDays, Days) = earlier.Count == days.Count ? ([], days) : (earlier, days[earlier.Count..]);
        CanFill = menu.CanChange && days.Count == 0;
    }

    private MenuDay ToDay(CalendarItemDto day, IReadOnlyList<string> people, DateOnly today)
    {
        var date = MenuDates.Day(day.Date);
        return new(
            day.Date,
            day.Date == today ? texts["Today", date] : MenuDates.WithCapital(date),
            day.Date == today,
            [.. day.MealOfTheDayTypeDtos.Select(meal => new MenuMeal(meal.Name, ToDishes(meal, people)))]);
    }

    private IReadOnlyList<MenuDish> ToDishes(MealOfTheDayTypeCalendarDto meal, IReadOnlyList<string> people)
    {
        var dishes = meal.Dishes.Zip(people, (dish, person) => (dish, person)).GroupBy(x => x.dish, x => x.person).ToList();
        return
        [
            .. dishes.Select(x => new MenuDish(
                x.Key.Id,
                x.Key.Name,
                people.Count == 1 ? null : dishes.Count == 1 ? texts["Everyone"].Value : string.Join(", ", x)))
        ];
    }

    private string NameOf(int place, MenuPersonGetDto? person) =>
        person is null ? texts["FreePlace", place]
        : IsUser(person) ? texts["You"]
        : person.Name ?? person.Email!;

    private bool IsUser(MenuPersonGetDto person) => person.UserId is { } id && id == session.User?.Id;

    /// <summary>
    /// For a missing menu, the text of the API is about ids, which people don't know.
    /// </summary>
    private string Explain(ApiError error) => error.Status == HttpStatusCode.NotFound ? texts["MenuNotFound"] : error.Text;
}
