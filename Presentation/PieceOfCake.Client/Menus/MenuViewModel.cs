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
/// One menu with its calendar: who eats what, and when. Its owner also chooses who eats from it.
/// </summary>
public partial class MenuViewModel(ApiClient api, Session session, IStringLocalizer<AppTexts> texts) : ObservableObject
{
    private MenuGetDto? _menu;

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
    /// All places, so the owner can remove people. Empty when the user may not change the menu.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasFreePlace))]
    public partial IReadOnlyList<MenuPlace> Places { get; private set; } = [];

    public bool HasFreePlace => Places.Any(x => x.Removal is null);

    /// <summary>
    /// Who gets the first free place: a name, or the email address of someone with an account.
    /// </summary>
    [ObservableProperty]
    public partial string NewPerson { get; set; } = "";

    [ObservableProperty]
    public partial string? PersonError { get; private set; }

    /// <summary>
    /// Who was added or removed last.
    /// </summary>
    [ObservableProperty]
    public partial string? PersonStatus { get; private set; }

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
        (_menu, Menu, Error, FillError, Deletion, Leaving) = (null, null, null, null, null, null);
        (NewPerson, PersonError, PersonStatus) = ("", null, null);
        var result = await api.GetAsync<MenuGetDto>(Url(id), cancellationToken);
        if (result.IsSuccess)
            Show(result.Value);
        else
            Error = texts.ExplainMenuError(result.Error);
    }

    /// <summary>
    /// Lets the API choose the dishes.
    /// </summary>
    [RelayCommand]
    private async Task FillAsync()
    {
        if (_menu is not { } menu || !CanFill)
            return;

        FillError = null;
        var result = await api.PostAsync<MenuGetDto>($"{Url(menu.Id)}/calendar", new { });
        // People can have opened another menu in the meantime.
        if (_menu?.Id != menu.Id)
            return;

        if (result.IsSuccess)
            Show(result.Value);
        else
            FillError = texts.ExplainMenuError(result.Error);
    }

    [RelayCommand]
    private async Task AddPersonAsync()
    {
        var person = NewPerson.Trim();
        if (_menu is not { } menu || person.Length == 0)
            return;

        (PersonError, PersonStatus) = (null, null);
        var result = await api.PostAsync<MenuGetDto>(
            $"{Url(menu.Id)}/people",
            person.Contains('@') ? new MenuPersonAddDto(Email: person) : new MenuPersonAddDto(Name: person));
        if (_menu?.Id != menu.Id)
            return;

        if (result.IsFailure)
        {
            PersonError = texts.ExplainMenuError(result.Error);
            return;
        }

        Show(result.Value);
        (NewPerson, PersonStatus) = ("", texts["Added", person]);
    }

    /// <summary>
    /// Frees a place on the page, after its <see cref="MenuPlace.Removal"/>.
    /// </summary>
    [RelayCommand]
    private void RemovePerson(MenuPlace place)
    {
        if (_menu is null || place.Removal is not { IsDeleted: true })
            return;

        Show(_menu with { People = [.. _menu.People.Where(x => x.Place != place.Number)] });
        (PersonError, PersonStatus) = (null, texts["Removed", place.Name]);
    }

    private static string Url(Guid id) => $"api/menus/{id}";

    private void Show(MenuGetDto menu)
    {
        _menu = menu;
        var url = Url(menu.Id);
        // In the order of the places, because each meal has its dishes in that order too.
        var names = Enumerable.Range(1, menu.NumberOfPeople)
            .Select(place => NameOf(place, menu.People.FirstOrDefault(x => x.Place == place))).ToList();
        // Users can have the same name. Then their places tell them apart.
        var people = names.Select((name, index) => names.Count(x => x == name) > 1 ? $"{name} ({index + 1})" : name).ToList();
        var today = DateOnly.FromDateTime(DateTime.Now);
        var days = menu.CalendarItems.Select(x => ToDay(x, people, today)).ToList();
        var earlier = days.Where(x => x.Date < today).ToList();

        Menu = MenuOverview.Create(menu, session);
        People = string.Join(", ", people);
        (EarlierDays, Days) = earlier.Count == days.Count ? ([], days) : (earlier, days[earlier.Count..]);
        CanFill = menu.CanChange && days.Count == 0;

        Places = !menu.CanChange ? [] : [.. people.Select((name, index) => ToPlace((ushort)(index + 1), name))];
        MenuPlace ToPlace(ushort number, string name) => new(
            number,
            name,
            menu.People.Any(x => x.Place == number)
                ? new DeleteViewModel(api, $"{url}/people/{number}", texts.ExplainMenuError)
                : null);

        // These can have an open question, so they stay when only the people or the dishes change.
        Deletion = menu.CanChange ? Deletion ?? new DeleteViewModel(api, url, texts.ExplainMenuError) : null;
        var ownPlace = menu.People.FirstOrDefault(IsUser)?.Place;
        Leaving = ownPlace is not null && menu.Owner?.Id != session.User?.Id
            ? Leaving ?? new DeleteViewModel(api, $"{url}/people/{ownPlace}", texts.ExplainMenuError)
            : null;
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
        : person.Name;

    private bool IsUser(MenuPersonGetDto person) => person.UserId is { } id && id == session.User?.Id;
}
