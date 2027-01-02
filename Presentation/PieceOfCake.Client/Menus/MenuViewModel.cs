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
    private readonly Dictionary<ushort, string> _links = [];
    private readonly Dictionary<(DateOnly Date, Guid DishId), DishChoice> _choices = [];
    private MenuGetDto? _menu;

    /// <summary>
    /// The calendar that the user is choosing, which isn't saved yet.
    /// </summary>
    private IReadOnlyList<CalendarItemDto>? _proposal;

    [ObservableProperty]
    public partial MenuOverview? Menu { get; private set; }

    [ObservableProperty]
    public partial string? Error { get; private set; }

    /// <summary>
    /// Everyone who eats from the menu, and its free places. With their numbers, because the calendar only shows those.
    /// </summary>
    [ObservableProperty]
    public partial string People { get; private set; } = "";

    /// <summary>
    /// All places, so the owner can remove people. Empty when the user may not change the menu.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasFreePlace))]
    public partial IReadOnlyList<MenuPlace> Places { get; private set; } = [];

    /// <summary>
    /// Places with an invitation don't count.
    /// </summary>
    public bool HasFreePlace => Places.Any(x => x.NewPerson is not null);

    [ObservableProperty]
    public partial string? InviteError { get; private set; }

    /// <summary>
    /// Who was added, removed or invited last.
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

    /// <summary>
    /// The menu has dishes that the user may still change: the ones from today on.
    /// </summary>
    [ObservableProperty]
    public partial bool CanChangeDishes { get; private set; }

    /// <summary>
    /// The page shows a proposal. The user selects dishes, shuffles the others, and saves or cancels it.
    /// </summary>
    [ObservableProperty]
    public partial bool IsChoosing { get; private set; }

    /// <summary>
    /// Waits for the API, so the dishes can't change now.
    /// </summary>
    public bool IsBusy => ShuffleCommand.IsRunning || ShuffleDishCommand.IsRunning || SaveDishesCommand.IsRunning;

    [ObservableProperty]
    public partial string? CalendarError { get; private set; }

    /// <summary>
    /// What the last shuffle did, or that the dishes are saved.
    /// </summary>
    [ObservableProperty]
    public partial string? CalendarStatus { get; private set; }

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
        (_menu, Menu, Error, Deletion, Leaving) = (null, null, null, null, null);
        StopChoosing();
        (Places, InviteError, PersonStatus) = ([], null, null);
        _links.Clear();
        var result = await api.GetAsync<MenuGetDto>(Url(id), cancellationToken);
        if (result.IsSuccess)
            Show(result.Value);
        else
            Error = texts.ExplainMenuError(result.Error);
    }

    /// <summary>
    /// Starts with the dishes of the menu. All of them are selected, because people chose them before.
    /// </summary>
    [RelayCommand]
    private void ChangeDishes()
    {
        if (_menu is not { } menu || !CanChangeDishes)
            return;

        StopChoosing();
        _proposal = [.. menu.CalendarItems];
        foreach (var (date, dishId) in DishesOf(_proposal.Where(x => !IsOver(menu, x))))
            GetChoice(date, dishId).IsSelected = true;
        Show(menu);
    }

    /// <summary>
    /// Lets the API propose dishes: for an empty menu, or in place of the ones that aren't selected.
    /// </summary>
    [RelayCommand]
    private async Task ShuffleAsync()
    {
        if (!(CanFill || IsChoosing))
            return;

        var before = _proposal;
        if (await ProposeAsync(onlyDish: null) is { } proposal && before is not null)
            CalendarStatus = texts[
                !DishesOf(before).SequenceEqual(DishesOf(proposal)) ? "Shuffled"
                : DishesOf(proposal).Any(x => _choices.GetValueOrDefault(x) is { IsSelected: false }) ? "NoOtherDishes"
                : "AllDishesSelected"];
    }

    /// <summary>
    /// Replaces only this dish, on its day. Everything else stays, also what isn't selected.
    /// </summary>
    [RelayCommand]
    private async Task ShuffleDishAsync(MenuDish dish)
    {
        if (_proposal is not { } before || dish.Choice is not { } choice)
            return;

        if (await ProposeAsync(new DishOnDayDto(choice.Date, choice.DishId)) is { } proposal)
            CalendarStatus = DishesOf(before).SequenceEqual(DishesOf(proposal)) ? texts["NoOtherDish"] : texts["DishReplaced", dish.Name];
    }

    /// <summary>
    /// Shows what the API proposes. Empty when it failed, or when people did something else in the meantime.
    /// </summary>
    private async Task<IReadOnlyList<CalendarItemDto>?> ProposeAsync(DishOnDayDto? onlyDish)
    {
        if (_menu is not { } menu)
            return null;

        (CalendarError, CalendarStatus) = (null, null);
        var before = _proposal;
        var result = await api.PostAsync<CalendarItemDto[]>($"{Url(menu.Id)}/calendar/shuffle", new CalendarShuffleDto
        {
            Today = Today,
            Days = ToDays(before ?? []),
            SelectedDishes = [.. _choices.Values.Where(x => x.IsSelected).Select(x => new DishOnDayDto(x.Date, x.DishId))],
            OnlyDish = onlyDish
        });
        // People can have opened another menu or cancelled in the meantime.
        if (_menu?.Id != menu.Id || _proposal != before)
            return null;

        if (result.IsFailure)
        {
            CalendarError = texts.ExplainMenuError(result.Error);
            return null;
        }

        Use(result.Value);
        Show(_menu);
        return result.Value;
    }

    private void Use(IReadOnlyList<CalendarItemDto> proposal)
    {
        _proposal = proposal;
        // A dish that is gone from a day isn't selected anymore, also when a shuffle brings it back.
        foreach (var gone in _choices.Keys.Except(DishesOf(proposal)).ToList())
            _choices.Remove(gone);
    }

    /// <summary>
    /// Everyone eats this dish at the meal, and it is selected. When it has too few servings, it is cooked more than once.
    /// </summary>
    [RelayCommand]
    private void ApplyToEveryone(DishForEveryone dish)
    {
        // The answer of the API is for the dishes that it got.
        if (_menu is not { } menu || _proposal is not { } proposal || IsBusy)
            return;

        Use(
        [
            .. proposal.Select(day => day.Date != dish.Date ? day : day with
            {
                MealOfTheDayTypeDtos = [.. day.MealOfTheDayTypeDtos.Select(meal => meal.Id != dish.MealTypeId ? meal : meal with
                {
                    Dishes = [.. meal.Dishes.Select(_ => meal.Dishes.First(x => x.Id == dish.DishId))]
                })]
            })
        ]);
        GetChoice(dish.Date, dish.DishId).IsSelected = true;
        (CalendarError, CalendarStatus) = (null, null);
        Show(menu);
    }

    /// <summary>
    /// Saves the dishes that the page shows, also the ones that aren't selected.
    /// </summary>
    [RelayCommand]
    private async Task SaveDishesAsync()
    {
        if (_menu is not { } menu || _proposal is not { } proposal)
            return;

        (CalendarError, CalendarStatus) = (null, null);
        var result = await api.PutAsync<MenuGetDto>(
            $"{Url(menu.Id)}/calendar", new CalendarUpdateDto { Today = Today, Days = ToDays(proposal) });
        if (_menu?.Id != menu.Id)
            return;

        if (result.IsFailure)
        {
            CalendarError = texts.ExplainMenuError(result.Error);
            return;
        }

        StopChoosing();
        Show(result.Value);
        CalendarStatus = texts["DishesSaved"];
    }

    /// <summary>
    /// Goes back to the dishes that are saved.
    /// </summary>
    [RelayCommand]
    private void CancelDishes()
    {
        StopChoosing();
        if (_menu is not null)
            Show(_menu);
    }

    private void StopChoosing()
    {
        (_proposal, CalendarError, CalendarStatus) = (null, null, null);
        _choices.Clear();
    }

    private DishChoice GetChoice(DateOnly date, Guid dishId)
    {
        if (!_choices.TryGetValue((date, dishId), out var choice))
            _choices.Add((date, dishId), choice = new DishChoice(date, dishId));
        return choice;
    }

    private static DateOnly Today => DateOnly.FromDateTime(DateTime.Now);

    /// <summary>
    /// What people ate already doesn't change anymore. A menu that never had dishes has nothing to keep.
    /// </summary>
    private static bool IsOver(MenuGetDto menu, CalendarItemDto day) => menu.CalendarItems.Any() && day.Date < Today;

    private static CalendarDayDto[] ToDays(IEnumerable<CalendarItemDto> calendar) =>
    [
        .. calendar.Select(day => new CalendarDayDto(
            day.Date,
            [.. day.MealOfTheDayTypeDtos.Select(meal => new CalendarMealDto(meal.Id, [.. meal.Dishes.Select(x => x.Id)]))]))
    ];

    private static IEnumerable<(DateOnly Date, Guid DishId)> DishesOf(IEnumerable<CalendarItemDto> calendar) =>
        calendar.SelectMany(day => day.MealOfTheDayTypeDtos.SelectMany(meal => meal.Dishes).Select(dish => (day.Date, dish.Id)));

    /// <summary>
    /// Adds who is in the field of a place. The API chooses the place, and that can be another one: the first that is free.
    /// </summary>
    [RelayCommand]
    private async Task AddPersonAsync(MenuPlace place)
    {
        if (_menu is not { } menu || place.NewPerson is not { } newPerson || newPerson.Text.Trim() is not { Length: > 0 } person)
            return;

        (newPerson.Error, InviteError, PersonStatus) = (null, null, null);
        var result = await api.PostAsync<MenuGetDto>(
            $"{Url(menu.Id)}/people",
            person.Contains('@') ? new MenuPersonAddDto(Email: person) : new MenuPersonAddDto(Name: person));
        if (_menu?.Id != menu.Id)
            return;

        if (result.IsFailure)
        {
            newPerson.Error = texts.ExplainMenuError(result.Error);
            return;
        }

        // The first free place is taken now. What people typed there moves to the field that they used, so it isn't lost.
        if (Places.FirstOrDefault(x => x.NewPerson is not null)?.NewPerson is { } first)
        {
            (newPerson.Text, newPerson.Error) = (first.Text, first.Error);
            (first.Text, first.Error) = ("", null);
        }

        Show(result.Value);
        PersonStatus = texts["Added", person];
    }

    /// <summary>
    /// Frees a place on the page, after its <see cref="MenuPlace.Removal"/>.
    /// </summary>
    [RelayCommand]
    private void RemovePerson(MenuPlace place)
    {
        if (_menu is null || place.Removal is not { IsDeleted: true })
            return;

        // The API also ends the invitation for that place.
        Show(_menu with
        {
            People = [.. _menu.People.Where(x => x.Place != place.Number)],
            Invitations = InvitationsExcept(_menu, place)
        });
        (InviteError, PersonStatus) = (null, texts["Removed", place.Name]);
    }

    /// <summary>
    /// Makes a link with which someone can take the place. The previous link for it stops working.
    /// </summary>
    [RelayCommand]
    private async Task InviteAsync(MenuPlace place)
    {
        if (_menu is not { } menu || !place.CanInvite)
            return;

        (InviteError, PersonStatus) = (null, null);
        var result = await api.PostAsync<MenuInvitationCreatedDto>($"{Url(menu.Id)}/invitations/{place.Number}", new { });
        if (_menu?.Id != menu.Id)
            return;

        if (result.IsFailure)
        {
            InviteError = texts.ExplainMenuError(result.Error);
            return;
        }

        _links[place.Number] = api.GetPageAddress($"invitation/{result.Value.Code}");
        Show(_menu with { Invitations = [.. InvitationsExcept(_menu, place), new(place.Number, result.Value.ExpiresAt)] });
        PersonStatus = texts["InvitationReady", place.Name];
    }

    /// <summary>
    /// Shows that nobody is invited anymore, after the <see cref="MenuPlaceInvitation.Cancellation"/>.
    /// </summary>
    [RelayCommand]
    private void RemoveInvitation(MenuPlace place)
    {
        if (_menu is null || place.Invitation is not { Cancellation.IsDeleted: true })
            return;

        Show(_menu with { Invitations = InvitationsExcept(_menu, place) });
        (InviteError, PersonStatus) = (null, texts["InvitationCancelled", place.Name]);
    }

    private static MenuInvitationGetDto[] InvitationsExcept(MenuGetDto menu, MenuPlace place) =>
        [.. menu.Invitations.Where(x => x.Place != place.Number)];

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
        var today = Today;
        var days = (_proposal ?? menu.CalendarItems)
            .Select(x => ToDay(x, today, isChoosing: _proposal is not null && !IsOver(menu, x))).ToList();
        var earlier = days.Where(x => x.Date < today).ToList();

        Menu = MenuOverview.Create(menu, session);
        // A free place has its number already, and one person doesn't need any.
        People = string.Join(", ", names.Select((name, index) =>
            names.Count > 1 && menu.People.Any(x => x.Place == index + 1) ? $"{index + 1}. {name}" : name));
        (EarlierDays, Days) = earlier.Count == days.Count ? ([], days) : (earlier, days[earlier.Count..]);
        IsChoosing = _proposal is not null;
        CanFill = menu.CanChange && days.Count == 0;
        CanChangeDishes = menu.CanChange && !IsChoosing && days.Count > 0 && menu.EndDate >= today;

        Places = !menu.CanChange ? [] : [.. people.Select((name, index) => ToPlace((ushort)(index + 1), name))];
        MenuPlace ToPlace(ushort number, string name)
        {
            var person = menu.People.FirstOrDefault(x => x.Place == number);
            var invitation = menu.Invitations.FirstOrDefault(x => x.Place == number);
            return new(
                number,
                name,
                person is null ? null : new DeleteViewModel(api, $"{url}/people/{number}", texts.ExplainMenuError),
                CanInvite: person?.UserId is null,
                invitation is null ? null : new(
                    MenuDates.Day(DateOnly.FromDateTime(invitation.ExpiresAt.LocalDateTime)),
                    _links.GetValueOrDefault(number),
                    new DeleteViewModel(api, $"{url}/invitations/{number}", texts.ExplainMenuError)),
                // What people typed stays when only another place changes.
                person is null && invitation is null
                    ? Places.FirstOrDefault(x => x.Number == number)?.NewPerson ?? new NewPersonViewModel()
                    : null);
        }

        // These can have an open question, so they stay when only the people or the dishes change.
        Deletion = menu.CanChange ? Deletion ?? new DeleteViewModel(api, url, texts.ExplainMenuError) : null;
        var ownPlace = menu.People.FirstOrDefault(IsUser)?.Place;
        Leaving = ownPlace is not null && menu.Owner?.Id != session.User?.Id
            ? Leaving ?? new DeleteViewModel(api, $"{url}/people/{ownPlace}", texts.ExplainMenuError)
            : null;
    }

    private MenuDay ToDay(CalendarItemDto day, DateOnly today, bool isChoosing)
    {
        var date = MenuDates.Day(day.Date);
        return new(
            day.Date,
            day.Date == today ? texts["Today", date] : MenuDates.WithCapital(date),
            day.Date == today,
            [.. day.MealOfTheDayTypeDtos.Select(meal => new MenuMeal(meal.Name, ToDishes(day.Date, meal, isChoosing)))]);
    }

    private IReadOnlyList<MenuDish> ToDishes(DateOnly date, MealOfTheDayTypeCalendarDto meal, bool isChoosing)
    {
        // There is one for each place, in that order. Numbers, because a name can be as long as an email address.
        var dishes = meal.Dishes.Select((dish, index) => (dish, place: index + 1)).GroupBy(x => x.dish, x => x.place).ToList();
        return
        [
            .. dishes.Select(x => new MenuDish(
                x.Key.Id,
                x.Key.Name,
                dishes.Count > 1 ? string.Join(", ", x) : x.Count() > 1 ? texts["Everyone"].Value : null,
                isChoosing ? GetChoice(date, x.Key.Id) : null,
                isChoosing && dishes.Count > 1 ? new DishForEveryone(date, meal.Id, x.Key.Id) : null))
        ];
    }

    private string NameOf(int place, MenuPersonGetDto? person) =>
        person is null ? texts["FreePlace", place]
        : IsUser(person) ? texts["You"]
        : person.Name;

    private bool IsUser(MenuPersonGetDto person) => person.UserId is { } id && id == session.User?.Id;
}
