using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using PieceOfCake.Client.Accounts;
using PieceOfCake.Client.Api;
using PieceOfCake.Client.Dishes;
using PieceOfCake.Client.Menus;
using PieceOfCake.Contracts.DishFeature;
using PieceOfCake.Contracts.MenuFeature;
using PieceOfCake.DAL.Identity;

namespace PieceOfCake.WebApi.Tests;

/// <summary>
/// The logic behind the pages about menus, against the real API.
/// </summary>
[Collection(ApiCollection.Name)]
public class WebAppMenuTests(ApiFixture api) : IAsyncLifetime
{
    private static readonly DateOnly Today = DateOnly.FromDateTime(DateTime.Now);

    private readonly string _ownerEmail = $"{Guid.NewGuid():N}@example.com";
    private readonly string _guestEmail = $"{Guid.NewGuid():N}@example.com";
    private readonly ServiceProvider _owner = WebAppTests.NewWebApp(api.CreateClient());
    private readonly ServiceProvider _guest = WebAppTests.NewWebApp(api.CreateClient());

    public async Task InitializeAsync()
    {
        foreach (var (app, email) in new[] { (_owner, _ownerEmail), (_guest, _guestEmail) })
        {
            await api.RegisterAndLogin(email);
            Assert.Null(await WebAppTests.SignIn(app, email, "Correct-horse-1"));
        }
    }

    public async Task DisposeAsync()
    {
        await _owner.DisposeAsync();
        await _guest.DisposeAsync();
    }

    private static object User(IServiceProvider app) => new { userId = app.GetRequiredService<Session>().User!.Id };

    private static object Named(string name) => new { name };

    /// <summary>
    /// A meal type of its own, so the menus only get the dishes of this test.
    /// </summary>
    private async Task<MealOfTheDayTypeDto> NewMealType(params string[] dishes)
    {
        var created = await api.CreateSignedInClient(Roles.Admin)
            .PostAsJsonAsync("/api/meal-of-the-day-types", new { name = $"Meal {Guid.NewGuid():N}"[..20] });
        var mealType = (await created.Content.ReadFromJsonAsync<MealOfTheDayTypeDto>())!;
        foreach (var dish in dishes)
        {
            var form = _owner.GetRequiredService<DishFormViewModel>();
            await form.LoadCommand.ExecuteAsync(null);
            (form.Name, form.Description, form.Servings) = (dish, "Boil.", 1);
            form.MealTypes.Single(x => x.Id == mealType.Id).IsChosen = true;
            var row = form.Ingredients[0];
            (row.ProductName, row.Quantity, row.MeasureUnitId) = ("Lentils", 1, form.MeasureUnits.Single(x => x.Name == "kg").Id);
            await form.SaveCommand.ExecuteAsync(null);
            Assert.Null(form.SaveError);
        }

        return mealType;
    }

    private async Task<MenuGetDto> NewMenu(MealOfTheDayTypeDto mealType, DateOnly start, DateOnly end, string? name, params object[] people)
    {
        var result = await _owner.GetRequiredService<ApiClient>().PostAsync<MenuGetDto>("api/menus", new
        {
            name, startDate = $"{start:yyyy-MM-dd}", endDate = $"{end:yyyy-MM-dd}", people, mealOfTheDayTypes = new[] { mealType.Id }
        });
        Assert.True(result.IsSuccess, result.IsFailure ? result.Error.Text : null);
        return result.Value;
    }

    private static async Task<MenuViewModel> OpenMenu(IServiceProvider app, Guid id)
    {
        var page = app.GetRequiredService<MenuViewModel>();
        await page.LoadCommand.ExecuteAsync(id);
        return page;
    }

    /// <summary>
    /// Takes the first proposal.
    /// </summary>
    private static async Task Fill(MenuViewModel page)
    {
        await page.ShuffleCommand.ExecuteAsync(null);
        Assert.Null(page.CalendarError);
        await page.SaveDishesCommand.ExecuteAsync(null);
        Assert.Equal((null, false), (page.CalendarError, page.IsChoosing));
    }

    private static MenuDish[] Dishes(IEnumerable<MenuDay> days) => [.. days.SelectMany(x => x.Meals).SelectMany(x => x.Dishes)];

    private static async Task<TodayViewModel> OpenToday(IServiceProvider app)
    {
        var page = app.GetRequiredService<TodayViewModel>();
        await page.LoadCommand.ExecuteAsync(null);
        Assert.Null(page.Error);
        return page;
    }

    private static async Task<MenuFormViewModel> OpenForm(IServiceProvider app, Guid? id = null)
    {
        var form = app.GetRequiredService<MenuFormViewModel>();
        await form.LoadCommand.ExecuteAsync(id);
        return form;
    }

    private static async Task AddPerson(MenuViewModel page, int number, string person)
    {
        var place = page.Places.Single(x => x.Number == number);
        place.NewPerson!.Text = person;
        await page.AddPersonCommand.ExecuteAsync(place);
    }

    private static async Task Remove(MenuViewModel page, int number)
    {
        var place = page.Places.Single(x => x.Number == number);
        place.Removal!.AskCommand.Execute(null);
        await place.Removal.DeleteCommand.ExecuteAsync(null);
        page.RemovePersonCommand.Execute(place);
    }

    private static async Task<IReadOnlyList<MenuOverview>> OpenList(IServiceProvider app)
    {
        var list = app.GetRequiredService<MenuListViewModel>();
        await list.LoadCommand.ExecuteAsync(null);
        Assert.Null(list.Error);
        return list.Menus;
    }

    private static void UseLanguage(string culture) =>
        CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(culture);

    [Fact]
    public async Task List_Should_Start_With_The_Newest_Period_And_Say_Whose_Menu_It_Is()
    {
        UseLanguage("en-US");
        Assert.Empty(await OpenList(_owner));
        var mealType = await NewMealType();
        var old = await NewMenu(mealType, new(2025, 12, 29), new(2026, 1, 4), null, User(_owner));
        var oneDay = await NewMenu(mealType, new(2026, 3, 1), new(2026, 3, 1), null, Named("Maria"), Named("Ivan"));
        var holiday = await NewMenu(mealType, new(2026, 2, 1), new(2026, 2, 28), "Holiday", User(_guest));

        Assert.Equal(
            [
                new(oneDay.Id, "1 Mar 2026", null, null, 2, mealType.Name),
                new(holiday.Id, "Holiday", "1 Feb 2026 – 28 Feb 2026", null, 1, mealType.Name),
                new(old.Id, "29 Dec 2025 – 4 Jan 2026", null, null, 1, mealType.Name)
            ],
            await OpenList(_owner));
        var forGuest = Assert.Single(await OpenList(_guest));
        Assert.Equal((holiday.Id, _ownerEmail), (forGuest.Id, forGuest.OtherOwner));
    }

    [Fact]
    public async Task Owner_Should_Fill_The_Calendar_And_See_Who_Eats_What()
    {
        UseLanguage("en-US");
        var mealType = await NewMealType("Soup", "Pie");
        var menu = await NewMenu(mealType, Today.AddDays(-1), Today.AddDays(1), "Holiday", User(_owner), Named("Maria"), User(_guest));
        var update = new { id = menu.Id, name = "Holiday", menu.StartDate, menu.EndDate, numberOfPeople = 4, mealOfTheDayTypes = new[] { mealType.Id } };
        Assert.True((await _owner.GetRequiredService<ApiClient>().PutAsync<MenuGetDto>($"api/menus/{menu.Id}", update)).IsSuccess);

        var page = await OpenMenu(_owner, menu.Id);
        Assert.Equal(("Holiday", null), (page.Menu!.Title, page.Menu.OtherOwner));
        Assert.Equal($"1. You, 2. Maria, 3. {_guestEmail}, Free place 4", page.People);
        Assert.Empty(page.Days);
        Assert.True(page.CanFill);

        await Fill(page);
        Assert.Equal((null, false), (page.CalendarError, page.CanFill));
        Assert.Equal(Today.AddDays(-1), Assert.Single(page.EarlierDays).Date);
        Assert.Equal([(Today, true), (Today.AddDays(1), false)], page.Days.Select(x => (x.Date, x.IsToday)));
        Assert.StartsWith("Today, ", page.Days[0].Title);

        // Compared to the places in the answer of the API, because the app doesn't promise which dish comes first.
        page = await OpenMenu(_owner, menu.Id);
        var planned = (await _owner.GetRequiredService<ApiClient>().GetAsync<MenuGetDto>($"api/menus/{menu.Id}")).Value;
        foreach (var (day, plannedDay) in page.EarlierDays.Concat(page.Days).Zip(planned.CalendarItems))
        {
            var meal = Assert.Single(day.Meals);
            Assert.Equal(mealType.Name, meal.Name);
            var dishes = Assert.Single(plannedDay.MealOfTheDayTypeDtos).Dishes.ToList();
            Assert.Equal(2, meal.Dishes.Count);
            Assert.All(meal.Dishes, dish =>
                Assert.Equal(string.Join(", ", Enumerable.Range(1, 4).Where(place => dishes[place - 1].Id == dish.Id)), dish.People));
        }
    }

    [Fact]
    public async Task Same_Dish_For_All_Should_Not_Repeat_The_Places()
    {
        var mealType = await NewMealType("Soup");
        var forTwo = await NewMenu(mealType, Today, Today, null, User(_owner), Named("Maria"));
        var forOne = await NewMenu(mealType, Today, Today, null, User(_owner));

        foreach (var (menu, people) in new[] { (forTwo, "Everyone"), (forOne, null) })
        {
            var page = await OpenMenu(_owner, menu.Id);
            await Fill(page);
            var dish = Assert.Single(Assert.Single(Assert.Single(page.Days).Meals).Dishes);
            Assert.Equal(("Soup", people), (dish.Name, dish.People));
            Assert.Equal(people is null ? "You" : "1. You, 2. Maria", page.People);
        }
    }

    [Theory]
    [InlineData("bg-BG")]
    [InlineData("bg")]
    public async Task Menu_That_Is_Over_Should_Show_All_Days_In_The_Language_Of_The_User(string language)
    {
        UseLanguage(language);
        var mealType = await NewMealType("Soup");
        var menu = await NewMenu(mealType, new(2026, 1, 1), new(2026, 1, 2), null, Named("Maria"), Named("Ivan"));

        var page = await OpenMenu(_owner, menu.Id);
        await Fill(page);

        Assert.Empty(page.EarlierDays);
        Assert.Equal(["Четвъртък, 1 януари", "Петък, 2 януари"], page.Days.Select(x => x.Title));
        Assert.Equal("Всички", page.Days[0].Meals[0].Dishes[0].People);

        // The name of the day only gets a capital at the start.
        page = await OpenMenu(_owner, (await NewMenu(mealType, Today, Today, null, Named("Maria"))).Id);
        await Fill(page);
        Assert.Equal($"Днес, {Today:dddd, d MMMM}", Assert.Single(page.Days).Title);
    }

    [Fact]
    public async Task Owner_Should_Shuffle_Until_They_Like_The_Menu()
    {
        UseLanguage("en-US");
        // For one person, so each day has one dish. Two dishes are left after the first proposal.
        var mealType = await NewMealType("Soup", "Pie", "Stew", "Salad", "Rice");
        var menu = await NewMenu(mealType, Today, Today.AddDays(2), null, User(_guest));
        var page = await OpenMenu(_owner, menu.Id);

        await page.ShuffleCommand.ExecuteAsync(null);
        Assert.Equal((true, false, false), (page.IsChoosing, page.CanFill, page.CanChangeDishes));
        var first = Dishes(page.Days);
        Assert.Equal(3, first.Select(x => x.Id).Distinct().Count());
        Assert.All(first, x => Assert.False(x.Choice!.IsSelected));
        // Nobody sees it yet.
        Assert.Empty((await OpenMenu(_guest, menu.Id)).Days);

        first[1].Choice!.IsSelected = true;
        await page.ShuffleCommand.ExecuteAsync(null);
        var second = Dishes(page.Days);
        Assert.Equal(first[1].Id, second[1].Id);
        Assert.Equal([false, true, false], second.Select(x => x.Choice!.IsSelected));
        Assert.Empty(first.Select(x => x.Id).Intersect([second[0].Id, second[2].Id]));
        Assert.Equal("The dishes you didn’t select are shuffled.", page.CalendarStatus);

        foreach (var dish in second)
            dish.Choice!.IsSelected = true;
        await page.ShuffleCommand.ExecuteAsync(null);
        Assert.StartsWith("All dishes are selected", page.CalendarStatus);

        await page.SaveDishesCommand.ExecuteAsync(null);
        Assert.Equal((null, "The dishes are saved.", false, true), (page.CalendarError, page.CalendarStatus, page.IsChoosing, page.CanChangeDishes));
        Assert.All(Dishes(page.Days), x => Assert.Null(x.Choice));
        Assert.Equal(second.Select(x => x.Id), Dishes((await OpenMenu(_guest, menu.Id)).Days).Select(x => x.Id));
    }

    [Fact]
    public async Task Owner_Should_Change_The_Dishes_Of_A_Menu_That_Has_Started()
    {
        var mealType = await NewMealType("Soup", "Pie", "Stew");
        var menu = await NewMenu(mealType, Today.AddDays(-1), Today.AddDays(1), null, User(_owner));
        var page = await OpenMenu(_owner, menu.Id);
        await Fill(page);
        var saved = Dishes(page.EarlierDays.Concat(page.Days));

        // All are selected, so people only clear what they don't want. The day that is over can't change.
        page.ChangeDishesCommand.Execute(null);
        Assert.Equal((true, false), (page.IsChoosing, page.CanChangeDishes));
        Assert.Null(Assert.Single(Dishes(page.EarlierDays)).Choice);
        Assert.All(Dishes(page.Days), x => Assert.True(x.Choice!.IsSelected));

        // The dish of yesterday is the only other one.
        Dishes(page.Days)[0].Choice!.IsSelected = false;
        await page.ShuffleCommand.ExecuteAsync(null);
        Guid[] changed = [.. Dishes(page.EarlierDays.Concat(page.Days)).Select(x => x.Id)];
        Assert.Equal(saved[0].Id, changed[0]);
        Assert.NotEqual(saved[1].Id, changed[1]);
        Assert.Equal(saved[2].Id, changed[2]);

        page.CancelDishesCommand.Execute(null);
        Assert.Equal((false, true, null), (page.IsChoosing, page.CanChangeDishes, page.CalendarStatus));
        Assert.Equal(saved, Dishes(page.EarlierDays.Concat(page.Days)));

        // Nothing is left to change in a menu that is over, and only the owner can change one.
        var over = await NewMenu(mealType, Today.AddDays(-2), Today.AddDays(-1), null, User(_owner), User(_guest));
        page = await OpenMenu(_owner, over.Id);
        await Fill(page);
        Assert.Equal((2, false), (page.Days.Count, page.CanChangeDishes));
        var shared = await NewMenu(mealType, Today, Today, null, User(_owner), User(_guest));
        await Fill(await OpenMenu(_owner, shared.Id));
        Assert.True((await OpenMenu(_owner, shared.Id)).CanChangeDishes);
        Assert.False((await OpenMenu(_guest, shared.Id)).CanChangeDishes);
    }

    [Fact]
    public async Task Owner_Should_Shuffle_Only_One_Dish()
    {
        UseLanguage("en-US");
        // For one person, so each day has one dish. Two dishes are left after the first proposal.
        var menu = await NewMenu(await NewMealType("Soup", "Pie", "Stew", "Salad", "Rice"), Today, Today.AddDays(2), null, User(_owner));
        var page = await OpenMenu(_owner, menu.Id);
        await page.ShuffleCommand.ExecuteAsync(null);
        var first = Dishes(page.Days);
        first[1].Choice!.IsSelected = true;

        await page.ShuffleDishCommand.ExecuteAsync(first[1]);
        var second = Dishes(page.Days);
        // Nothing else changes, although it isn't selected.
        Assert.Equal([first[0], first[2]], [second[0], second[2]]);
        Assert.DoesNotContain(second[1].Id, first.Select(x => x.Id));
        Assert.False(second[1].Choice!.IsSelected);
        Assert.Equal((null, $"“{first[1].Name}” is replaced."), (page.CalendarError, page.CalendarStatus));

        menu = await NewMenu(await NewMealType("Soup"), Today, Today, null, User(_owner));
        page = await OpenMenu(_owner, menu.Id);
        await page.ShuffleCommand.ExecuteAsync(null);
        await page.ShuffleDishCommand.ExecuteAsync(Dishes(page.Days)[0]);
        Assert.Equal("There is no other dish for this meal yet.", page.CalendarStatus);
    }

    [Fact]
    public async Task Owner_Should_Apply_A_Dish_To_Everyone_At_A_Meal()
    {
        // Each dish has one serving, so nobody eats the same on the first day.
        var mealType = await NewMealType("Soup", "Pie", "Stew", "Salad");
        var menu = await NewMenu(mealType, Today, Today.AddDays(1), null, User(_owner), Named("Maria"), Named("Ivan"));
        var page = await OpenMenu(_owner, menu.Id);
        await page.ShuffleCommand.ExecuteAsync(null);
        var (today, tomorrow) = (Dishes(page.Days.Take(1)), Dishes(page.Days.Skip(1)));
        Assert.Equal(["1", "2", "3"], today.Select(x => x.People));
        today[0].Choice!.IsSelected = true;

        page.ApplyToEveryoneCommand.Execute(today[1].ForEveryone);
        var applied = Assert.Single(Dishes(page.Days.Take(1)));
        Assert.Equal((today[1].Id, "Everyone", true, null), (applied.Id, applied.People, applied.Choice!.IsSelected, applied.ForEveryone));
        Assert.Equal(tomorrow, Dishes(page.Days.Skip(1)));

        await page.ShuffleCommand.ExecuteAsync(null);
        Assert.Equal(applied, Assert.Single(Dishes(page.Days.Take(1))));

        // The dish that it replaced isn't selected anymore when it comes back.
        applied.Choice.IsSelected = false;
        await page.ShuffleCommand.ExecuteAsync(null);
        Assert.All(Dishes(page.Days), x => Assert.False(x.Choice!.IsSelected));

        page.ApplyToEveryoneCommand.Execute(Dishes(page.Days)[0].ForEveryone);
        await page.SaveDishesCommand.ExecuteAsync(null);
        var saved = Dishes((await OpenMenu(_owner, menu.Id)).Days)[0];
        Assert.Equal(("Everyone", null, null), (saved.People, saved.Choice, saved.ForEveryone));
    }

    [Fact]
    public async Task Shuffle_Should_Say_When_There_Are_No_Other_Dishes()
    {
        var menu = await NewMenu(await NewMealType("Soup"), Today, Today.AddDays(1), null, User(_owner), Named("Maria"));
        var page = await OpenMenu(_owner, menu.Id);
        await page.ShuffleCommand.ExecuteAsync(null);

        // The same dish on two days, and people only select it on one of them.
        Dishes(page.Days)[0].Choice!.IsSelected = true;
        await page.ShuffleCommand.ExecuteAsync(null);
        Assert.Equal([true, false], Dishes(page.Days).Select(x => x.Choice!.IsSelected));
        Assert.StartsWith("Nothing changed.", page.CalendarStatus);

        // Another browser changed the menu in the meantime.
        var update = new { id = menu.Id, menu.StartDate, menu.EndDate, numberOfPeople = 3, mealOfTheDayTypes = menu.MealOfTheDayTypes.Select(x => x.Id) };
        Assert.True((await _owner.GetRequiredService<ApiClient>().PutAsync<MenuGetDto>($"api/menus/{menu.Id}", update)).IsSuccess);
        await page.SaveDishesCommand.ExecuteAsync(null);
        Assert.Equal(("The menu was changed in the meantime. Load the page again.", true), (page.CalendarError, page.IsChoosing));
    }

    [Fact]
    public async Task Menu_Without_Suitable_Dishes_Should_Say_Why_It_Stays_Empty()
    {
        var menu = await NewMenu(await NewMealType(), Today, Today, null, User(_owner));
        var page = await OpenMenu(_owner, menu.Id);

        await page.ShuffleCommand.ExecuteAsync(null);

        Assert.StartsWith("Add a dish for these meals first", page.CalendarError);
        Assert.Equal((true, false, null), (page.CanFill, page.IsChoosing, page.Error));
        Assert.Empty(page.Days);
    }

    [Fact]
    public async Task First_Page_Should_Show_What_The_User_Eats_Today()
    {
        UseLanguage("en-US");
        var empty = await OpenToday(_owner);
        Assert.Equal($"Today, {Today:dddd, d MMMM}", empty.Title);
        Assert.Empty(empty.Menus);

        // Each dish is enough for one person, so the owner and the guest get different ones.
        var mealType = await NewMealType("Soup", "Salad");
        var shared = await NewMenu(mealType, Today.AddDays(-1), Today, "Holiday", User(_owner), User(_guest));
        var own = await NewMenu(mealType, Today, Today.AddDays(1), null, Named("Maria"), User(_owner));
        var ofOthers = await NewMenu(mealType, Today, Today, "Party", Named("Maria"));
        foreach (var menu in new[] { shared, own, ofOthers })
            await Fill(await OpenMenu(_owner, menu.Id));
        // Without dishes there is nothing to show.
        await NewMenu(mealType, Today, Today, "Empty", User(_owner));

        var forOwner = (await OpenToday(_owner)).Menus;
        var forGuest = Assert.Single((await OpenToday(_guest)).Menus);

        Assert.Equal(
            [(shared.Id, "Holiday", null), (own.Id, $"{Today:d MMM yyyy} – {Today.AddDays(1):d MMM yyyy}", null)],
            forOwner.Select(x => (x.Id, x.Title, x.OtherOwner)));
        Assert.Equal((shared.Id, "Holiday", _ownerEmail), (forGuest.Id, forGuest.Title, forGuest.OtherOwner));
        Assert.Equal(await OwnDishToday(_owner, shared.Id), ReadDish(forOwner[0]));
        Assert.Equal(await OwnDishToday(_owner, own.Id), ReadDish(forOwner[1]));
        Assert.Equal(await OwnDishToday(_guest, shared.Id), ReadDish(forGuest));
        Assert.NotEqual(ReadDish(forOwner[0]), ReadDish(forGuest));

        // In Thai, this year is more than 500 years later. The API needs the same date in every language.
        UseLanguage("th-TH");
        Assert.Equal(2, (await OpenToday(_owner)).Menus.Count);

        // The same dish as in the calendar on the page of the menu.
        async Task<Guid> OwnDishToday(IServiceProvider app, Guid id)
        {
            var page = await OpenMenu(app, id);
            var place = Assert.Single(page.People.Split(", "), x => x.EndsWith(". You")).Split('.')[0];
            return Assert.Single(page.Days.Single(x => x.IsToday).Meals.Single().Dishes, x => x.People!.Split(", ").Contains(place)).Id;
        }

        Guid ReadDish(TodayMenu menu)
        {
            var meal = Assert.Single(menu.Meals);
            Assert.Equal(mealType.Name, meal.Name);
            return Assert.Single(meal.Dishes).Id;
        }
    }

    [Fact]
    public async Task Owner_Should_Add_A_Menu_And_Choose_Who_Eats()
    {
        var mealType = await NewMealType("Soup");
        var form = await OpenForm(_owner);
        Assert.Equal((Today, Today.AddDays(6), 1, true), (form.StartDate, form.EndDate, form.NumberOfPeople, form.IsUserEating));

        (form.Name, form.EndDate, form.NumberOfPeople) = (" Holiday ", Today, 3);
        await form.SaveCommand.ExecuteAsync(null);
        Assert.NotNull(form.SaveError);
        Assert.Null(form.SavedId);
        form.MealTypes.Single(x => x.Id == mealType.Id).IsChosen = true;
        await form.SaveCommand.ExecuteAsync(null);
        Assert.Null(form.SaveError);

        var page = await OpenMenu(_owner, form.SavedId!.Value);
        Assert.Equal(("Holiday", "1. You, Free place 2, Free place 3"), (page.Menu!.Title, page.People));
        await Fill(page);

        // The API gives the first free place, so what is already typed there moves to the other field.
        page.Places[1].NewPerson!.Text = "Ivan";
        await AddPerson(page, 3, $" {_guestEmail} ");
        Assert.Equal(($"1. You, 2. {_guestEmail}, Free place 3", $"“{_guestEmail}” is added."), (page.People, page.PersonStatus));
        Assert.Equal([null, null, "Ivan"], page.Places.Select(x => x.NewPerson?.Text));
        Assert.Single(await OpenList(_guest));

        // The text stays, so people can correct it.
        await AddPerson(page, 3, "nobody@example.com");
        Assert.Equal(("nobody@example.com", null), (page.Places[2].NewPerson!.Text, page.PersonStatus));
        Assert.Equal("There is no account with the email address nobody@example.com.", page.Places[2].NewPerson!.Error);

        Assert.True(page.HasFreePlace);
        await AddPerson(page, 3, "Maria");
        Assert.Equal($"1. You, 2. {_guestEmail}, 3. Maria", page.People);
        Assert.False(page.HasFreePlace);

        await Remove(page, 2);
        Assert.Equal(("1. You, Free place 2, 3. Maria", $"“{_guestEmail}” is removed."), (page.People, page.PersonStatus));
        Assert.Equal(("", null), (page.Places[1].NewPerson!.Text, page.Places[1].NewPerson!.Error));
        Assert.True(page.HasFreePlace);
        Assert.Empty(await OpenList(_guest));

        // Choosing people never changes the dishes, and the page shows what the API has.
        Assert.Single(page.Days);
        var reopened = await OpenMenu(_owner, form.SavedId!.Value);
        Assert.Equal(page.People, reopened.People);
        Assert.Single(reopened.Days);
    }

    [Fact]
    public async Task New_Menu_Should_Not_Need_The_Owner_But_A_Period()
    {
        var mealType = await NewMealType();
        var form = await OpenForm(_owner);
        (form.IsUserEating, form.NumberOfPeople, form.EndDate) = (false, 2, null);
        form.MealTypes.Single(x => x.Id == mealType.Id).IsChosen = true;

        await form.SaveCommand.ExecuteAsync(null);
        Assert.Equal(("Choose the first and the last day.", null), (form.SaveError, form.SavedId));

        form.EndDate = form.StartDate;
        await form.SaveCommand.ExecuteAsync(null);
        Assert.Equal("Free place 1, Free place 2", (await OpenMenu(_owner, form.SavedId!.Value)).People);
    }

    [Fact]
    public async Task Form_Should_Say_When_A_Change_Empties_The_Calendar()
    {
        var mealType = await NewMealType("Soup");
        var id = (await NewMenu(mealType, Today, Today.AddDays(1), "Holiday", User(_owner), Named("Maria"))).Id;

        // Without dishes there is nothing to lose.
        var form = await OpenForm(_owner, id);
        form.NumberOfPeople = 3;
        Assert.False(form.WillEmptyCalendar);

        await Fill(await OpenMenu(_owner, id));
        form = await OpenForm(_owner, id);
        Assert.Equal(("Holiday", Today, Today.AddDays(1), 2), (form.Name, form.StartDate, form.EndDate, form.NumberOfPeople));
        Assert.Equal(mealType.Id, Assert.Single(form.MealTypes, x => x.IsChosen).Id);

        var notified = 0;
        form.PropertyChanged += (_, change) => notified += change.PropertyName == nameof(form.WillEmptyCalendar) ? 1 : 0;
        form.Name = "Weekend";
        Assert.Equal((false, 0), (form.WillEmptyCalendar, notified));
        var other = form.MealTypes.First(x => !x.IsChosen);
        foreach (var (change, undo) in new (Action, Action)[]
        {
            (() => form.StartDate = Today.AddDays(1), () => form.StartDate = Today), (() => form.EndDate = null, () => form.EndDate = Today.AddDays(1)),
            (() => form.NumberOfPeople = 3, () => form.NumberOfPeople = 2), (() => other.IsChosen = true, () => other.IsChosen = false)
        })
        {
            notified = 0;
            change();
            Assert.Equal((true, 1), (form.WillEmptyCalendar, notified));
            undo();
            Assert.False(form.WillEmptyCalendar);
        }

        await form.SaveCommand.ExecuteAsync(null);
        Assert.Equal(id, form.SavedId);
        var page = await OpenMenu(_owner, id);
        Assert.Equal(("Weekend", 2), (page.Menu!.Title, page.Days.Count));

        form = await OpenForm(_owner, id);
        form.NumberOfPeople = 1;
        await form.SaveCommand.ExecuteAsync(null);
        Assert.Equal(("2 people have a place in this menu. Remove 1 of them first.", null), (form.SaveError, form.SavedId));
        form.NumberOfPeople = 3;
        await form.SaveCommand.ExecuteAsync(null);
        page = await OpenMenu(_owner, id);
        Assert.Equal((0, true, "1. You, 2. Maria, Free place 3"), (page.Days.Count, page.CanFill, page.People));
    }

    [Fact]
    public async Task Menu_Of_Someone_Else_Should_Not_Open_In_The_Form()
    {
        var menu = await NewMenu(await NewMealType(), Today, Today, null, User(_owner), User(_guest));

        Assert.StartsWith("Only the owner", (await OpenForm(_guest, menu.Id)).Error);
        Assert.StartsWith("This menu doesn't exist.", (await OpenForm(_guest, Guid.NewGuid())).Error);
        var page = await OpenMenu(_guest, menu.Id);
        Assert.Empty(page.Places);
        Assert.False(page.HasFreePlace);
    }

    [Fact]
    public async Task People_Should_See_Names_And_No_Email_Addresses()
    {
        UseLanguage("en-US");
        foreach (var app in new[] { _owner, _guest })
            Assert.True((await app.GetRequiredService<Session>().ChangeDisplayNameAsync("Maria")).IsSuccess);
        var menu = await NewMenu(await NewMealType("Soup"), Today, Today, null, User(_guest), Named("Ivan"), Named("Maria"), User(_owner));
        await Fill(await OpenMenu(_owner, menu.Id));

        // Two others have the same name, so their places tell them apart, also where the owner changes who eats.
        var forOwner = await OpenMenu(_owner, menu.Id);
        Assert.Equal("1. Maria, 2. Ivan, 3. Maria, 4. You", forOwner.People);
        Assert.Equal(["Maria (1)", "Ivan", "Maria (3)", "You"], forOwner.Places.Select(x => x.Name));
        Assert.Null(forOwner.Menu!.OtherOwner);

        var forGuest = await OpenMenu(_guest, menu.Id);
        Assert.Equal(("Maria", "1. You, 2. Ivan, 3. Maria, 4. Maria"), (forGuest.Menu!.OtherOwner, forGuest.People));
        Assert.Equal("Maria", Assert.Single((await OpenToday(_guest)).Menus).OtherOwner);
        foreach (var url in new[] { "api/menus", $"api/menus/{menu.Id}", $"api/meals?date={Today:O}" })
            Assert.DoesNotContain("@example.com", await _guest.GetRequiredService<HttpClient>().GetStringAsync(url));
    }

    private static async Task<InvitationViewModel> OpenInvitation(IServiceProvider app, string link)
    {
        var page = app.GetRequiredService<InvitationViewModel>();
        await page.LoadCommand.ExecuteAsync(link.Split("/invitation/")[1]);
        return page;
    }

    [Fact]
    public async Task Guest_Should_Join_With_The_Link_Of_The_Owner()
    {
        UseLanguage("en-US");
        var menu = await NewMenu(await NewMealType("Soup"), new(2026, 3, 1), new(2026, 3, 1), "Holiday", User(_owner), Named("Maria"));
        await Fill(await OpenMenu(_owner, menu.Id));
        var page = await OpenMenu(_owner, menu.Id);
        Assert.Equal([false, true], page.Places.Select(x => x.CanInvite));

        await page.InviteCommand.ExecuteAsync(page.Places[1]);
        Assert.Equal((null, "The link for “Maria” is ready."), (page.InviteError, page.PersonStatus));
        var invited = page.Places[1].Invitation!;
        Assert.StartsWith("http://localhost/invitation/", invited.Link);
        Assert.Equal(DateTime.Now.AddDays(7).ToString("dddd, d MMMM"), invited.Until);

        // The page can't show the link again, but still knows about the invitation.
        var reopened = (await OpenMenu(_owner, menu.Id)).Places[1].Invitation!;
        Assert.Equal((null, invited.Until), (reopened.Link, reopened.Until));

        var forOwner = await OpenInvitation(_owner, invited.Link!);
        Assert.True(forOwner.Invitation!.IsInMenu);
        await forOwner.JoinCommand.ExecuteAsync(null);
        Assert.False(forOwner.IsJoined);

        var forGuest = await OpenInvitation(_guest, invited.Link!);
        Assert.Equal(
            new InvitationOverview(menu.Id, $"{_ownerEmail} invites you to this menu:", "Holiday", "1 Mar 2026", "Maria", IsInMenu: false),
            forGuest.Invitation);
        await forGuest.JoinCommand.ExecuteAsync(null);
        Assert.Equal((null, true), (forGuest.JoinError, forGuest.IsJoined));
        var joined = await OpenMenu(_guest, menu.Id);
        Assert.Equal($"1. {_ownerEmail}, 2. You", joined.People);
        Assert.Single(joined.Days);

        var again = await OpenInvitation(_guest, invited.Link!);
        Assert.StartsWith("This invitation doesn't work anymore.", again.Error);
        Assert.Null(again.Invitation);
    }

    [Fact]
    public async Task Owner_Should_Replace_And_Cancel_An_Invitation()
    {
        var menu = await NewMenu(await NewMealType(), Today, Today, null, User(_owner), Named("Maria"));
        var page = await OpenMenu(_owner, menu.Id);
        await page.InviteCommand.ExecuteAsync(page.Places[1]);
        var first = page.Places[1].Invitation!.Link!;
        await page.InviteCommand.ExecuteAsync(page.Places[1]);
        var second = page.Places[1].Invitation!.Link!;
        Assert.NotNull((await OpenInvitation(_guest, first)).Error);
        Assert.Null((await OpenInvitation(_guest, second)).Error);

        var place = page.Places[1];
        place.Invitation!.Cancellation.AskCommand.Execute(null);
        await place.Invitation.Cancellation.DeleteCommand.ExecuteAsync(null);
        page.RemoveInvitationCommand.Execute(place);
        Assert.Equal((null, "The invitation for “Maria” is cancelled."), (page.Places[1].Invitation, page.PersonStatus));
        Assert.Equal("1. You, 2. Maria", page.People);
        Assert.NotNull((await OpenInvitation(_guest, second)).Error);

        // An invited place isn't free for others, and removing the person ends the invitation too.
        await page.InviteCommand.ExecuteAsync(page.Places[1]);
        await Remove(page, 2);
        Assert.Null(page.Places[1].Invitation);
        Assert.True(page.HasFreePlace);
        await page.InviteCommand.ExecuteAsync(page.Places[1]);
        Assert.Equal((false, "1. You, Free place 2"), (page.HasFreePlace, page.People));
        Assert.Null((await OpenMenu(_owner, menu.Id)).Places[1].Invitation!.Link);
    }

    [Fact]
    public async Task Guest_Should_Only_Read_The_Menu_And_Be_Able_To_Leave()
    {
        var menu = await NewMenu(await NewMealType("Soup"), Today, Today, null, User(_owner), User(_guest));

        var page = await OpenMenu(_guest, menu.Id);
        Assert.Equal((_ownerEmail, $"1. {_ownerEmail}, 2. You"), (page.Menu!.OtherOwner, page.People));
        Assert.False(page.CanFill);
        Assert.Null(page.Deletion);

        page.Leaving!.AskCommand.Execute(null);
        await page.Leaving.DeleteCommand.ExecuteAsync(null);
        Assert.True(page.Leaving.IsDeleted);
        Assert.Empty(await OpenList(_guest));

        // Nothing of the menu may stay on the page.
        await page.LoadCommand.ExecuteAsync(menu.Id);
        Assert.StartsWith("This menu doesn't exist.", page.Error);
        Assert.Equal((null, null), (page.Menu, page.Leaving));
        Assert.Equal("1. You, Free place 2", (await OpenMenu(_owner, menu.Id)).People);
    }

    [Fact]
    public async Task Owner_Should_Delete_The_Menu_And_Not_Leave_It()
    {
        var menu = await NewMenu(await NewMealType(), Today, Today, null, User(_owner));
        var page = await OpenMenu(_owner, menu.Id);
        Assert.Null(page.Leaving);

        page.Deletion!.AskCommand.Execute(null);
        await page.Deletion.DeleteCommand.ExecuteAsync(null);

        Assert.True(page.Deletion.IsDeleted);
        Assert.Empty(await OpenList(_owner));
    }

    [Fact]
    public async Task Administrator_Should_See_Whose_Menu_It_Is_And_May_Leave_Or_Delete_It()
    {
        await using var admin = WebAppTests.NewWebApp(api.CreateClient());
        Assert.Null(await WebAppTests.SignIn(admin, $"test-{Roles.Admin}@example.com", "Correct-horse-1"));
        var mealType = await NewMealType();
        var withAdmin = await NewMenu(mealType, Today, Today, null, User(admin));
        var withoutAdmin = await NewMenu(mealType, Today, Today, null, User(_owner));

        var page = await OpenMenu(admin, withAdmin.Id);
        Assert.Equal((_ownerEmail, true), (page.Menu!.OtherOwner, page.CanFill));
        Assert.NotNull(page.Leaving);
        Assert.NotNull(page.Deletion);

        page = await OpenMenu(admin, withoutAdmin.Id);
        Assert.Equal(_ownerEmail, page.Menu!.OtherOwner);
        Assert.Null(page.Leaving);
        Assert.NotNull(page.Deletion);

        var list = await OpenList(admin);
        Assert.Contains(withAdmin.Id, list.Select(x => x.Id));
        Assert.DoesNotContain(withoutAdmin.Id, list.Select(x => x.Id));
    }
}
