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
        string[] people = ["You", "Maria", _guestEmail, "Free place 4"];
        Assert.Equal(string.Join(", ", people), page.People);
        Assert.Empty(page.Days);
        Assert.True(page.CanFill);

        await page.FillCommand.ExecuteAsync(null);
        Assert.Equal((null, false), (page.FillError, page.CanFill));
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
                Assert.Equal(string.Join(", ", people.Where((_, index) => dishes[index].Id == dish.Id)), dish.People));
        }
    }

    [Fact]
    public async Task Same_Dish_For_All_Should_Not_Repeat_The_Names()
    {
        var mealType = await NewMealType("Soup");
        var forTwo = await NewMenu(mealType, Today, Today, null, User(_owner), Named("Maria"));
        var forOne = await NewMenu(mealType, Today, Today, null, User(_owner));

        foreach (var (menu, people) in new[] { (forTwo, "Everyone"), (forOne, null) })
        {
            var page = await OpenMenu(_owner, menu.Id);
            await page.FillCommand.ExecuteAsync(null);
            var dish = Assert.Single(Assert.Single(Assert.Single(page.Days).Meals).Dishes);
            Assert.Equal(("Soup", people), (dish.Name, dish.People));
        }
    }

    [Fact]
    public async Task Menu_That_Is_Over_Should_Show_All_Days_In_The_Language_Of_The_User()
    {
        UseLanguage("bg-BG");
        var mealType = await NewMealType("Soup");
        var menu = await NewMenu(mealType, new(2026, 1, 1), new(2026, 1, 2), null, Named("Maria"), Named("Ivan"));

        var page = await OpenMenu(_owner, menu.Id);
        await page.FillCommand.ExecuteAsync(null);

        Assert.Empty(page.EarlierDays);
        Assert.Equal(["Четвъртък, 1 януари", "Петък, 2 януари"], page.Days.Select(x => x.Title));
        Assert.Equal("Всички", page.Days[0].Meals[0].Dishes[0].People);

        // The name of the day only gets a capital at the start.
        page = await OpenMenu(_owner, (await NewMenu(mealType, Today, Today, null, Named("Maria"))).Id);
        await page.FillCommand.ExecuteAsync(null);
        Assert.Equal($"Днес, {Today:dddd, d MMMM}", Assert.Single(page.Days).Title);
    }

    [Fact]
    public async Task Menu_Without_Suitable_Dishes_Should_Say_Why_It_Stays_Empty()
    {
        var menu = await NewMenu(await NewMealType(), Today, Today, null, User(_owner));
        var page = await OpenMenu(_owner, menu.Id);

        await page.FillCommand.ExecuteAsync(null);

        Assert.False(string.IsNullOrEmpty(page.FillError));
        Assert.Equal((true, null), (page.CanFill, page.Error));
        Assert.Empty(page.Days);
    }

    [Fact]
    public async Task Guest_Should_Only_Read_The_Menu_And_Be_Able_To_Leave()
    {
        var menu = await NewMenu(await NewMealType("Soup"), Today, Today, null, User(_owner), User(_guest));

        var page = await OpenMenu(_guest, menu.Id);
        Assert.Equal((_ownerEmail, $"{_ownerEmail}, You"), (page.Menu!.OtherOwner, page.People));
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
        Assert.Equal("You, Free place 2", (await OpenMenu(_owner, menu.Id)).People);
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
