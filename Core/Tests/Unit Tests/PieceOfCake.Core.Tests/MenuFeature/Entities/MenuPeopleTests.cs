using CSharpFunctionalExtensions;
using NSubstitute;
using PieceOfCake.Core.Common.Persistence;
using PieceOfCake.Core.MenuFeature.Entities;
using PieceOfCake.Core.MenuFeature.ValueObjects;
using PieceOfCake.Tests.Common.Fakes.Interfaces;

namespace PieceOfCake.Core.Tests.MenuFeature.Entities;

public class MenuPeopleTests : TestsBase
{
    private const string OnlyOnce = "Each person and each name can only be in a menu once.";

    private static readonly MenuPerson Owner = MenuPerson.ForUser(Guid.NewGuid());
    private static readonly MenuPerson Anna = MenuPerson.ForUser(Guid.NewGuid());
    private static readonly MenuPerson Boris = MenuPerson.ForUser(Guid.NewGuid());

    private MenuPerson Named (string name) => MenuPerson.Create(null, name, Resources).Value;

    private Result<Menu> Create (params MenuPerson[] people) =>
        Menu.Create(Owner.UserId, DateTime.Now, DateTime.Now, people, [GetRequiredService<IMealOfTheDayTypeFakes>().Lunch], Resources);

    private Result<Menu> ChangeNumberOfPeople (Menu menu, ushort numberOfPeople) =>
        menu.Update(DateTime.Now, DateTime.Now, numberOfPeople, menu.MealOfTheDayTypes, Resources);

    private static void AssertPeople (Menu menu, params (int Place, MenuPerson Person)[] expected) =>
        Assert.Equal(
            expected.Select(x => (x.Place, x.Person.UserId, x.Person.Name?.Value)),
            menu.People.OrderBy(x => x.Place).Select(x => ((int)x.Place, x.UserId, x.Name?.Value)));

    [Fact]
    public void Menu_Should_Be_For_Users_And_Names ()
    {
        var menu = Create(Anna, Named("Maria"), Owner).Value;

        Assert.Equal(3, menu.NumberOfPeople);
        AssertPeople(menu, (1, Anna), (2, Named("Maria")), (3, Owner));
    }

    [Fact]
    public void New_Menu_Should_Have_Free_Places_When_Asked ()
    {
        Result<Menu> CreateFor (ushort numberOfPeople, params MenuPerson[] people) => Menu.Create(
            Owner.UserId, DateTime.Now, DateTime.Now, people, [GetRequiredService<IMealOfTheDayTypeFakes>().Lunch], Resources,
            numberOfPeople: numberOfPeople);

        var menu = CreateFor(3, Owner).Value;
        Assert.Equal(3, menu.NumberOfPeople);
        menu.AddPerson(Anna, Resources);
        AssertPeople(menu, (1, Owner), (2, Anna));

        Assert.Empty(CreateFor(1).Value.People);
        Assert.Equal("Menu should have one or more people.", CreateFor(0).Error);
        Assert.Equal("A menu can't be for more than 20 people.", CreateFor(21, Owner).Error);
        Assert.Equal("2 people have a place in this menu. Remove 1 of them first.", CreateFor(1, Owner, Anna).Error);
    }

    [Fact]
    public void Owner_Should_Not_Have_To_Eat_From_The_Menu ()
    {
        var menu = Create(Anna).Value;

        Assert.Equal(Owner.UserId, menu.OwnerId);
        AssertPeople(menu, (1, Anna));
    }

    [Fact]
    public void Person_Should_Be_A_User_Or_A_Name ()
    {
        var id = Guid.NewGuid();

        foreach (var (userId, name, expected) in new (Guid?, string?, string)[]
        {
            (null, null, "Each person needs either a user or a name."), (id, "Maria", "Each person needs either a user or a name."),
            (null, " ", "Person must have a name."), (null, new string('a', 51), "Person name can't be longer than 50 characters.")
        })
            Assert.Equal(expected, MenuPerson.Create(userId, name, Resources).Error);

        Assert.Equal(id, MenuPerson.Create(id, null, Resources).Value.UserId);
        Assert.Equal("Maria", Named(" Maria ").Name!.Value);
    }

    [Fact]
    public void Everyone_Should_Be_In_The_Menu_Once ()
    {
        Assert.Equal(OnlyOnce, Create(Anna, Boris, Anna).Error);
        Assert.Equal(OnlyOnce, Create(Named("Maria"), Named("maria")).Error);

        var menu = Create(Anna, Named("Maria"), Boris).Value;
        menu.RemovePerson(3);
        Assert.Equal(OnlyOnce, menu.AddPerson(Named("MARIA"), Resources).Error);

        // Someone who already has a place keeps it.
        Assert.True(menu.AddPerson(Anna, Resources).IsSuccess);
        AssertPeople(menu, (1, Anna), (2, Named("Maria")));
    }

    [Fact]
    public void Person_Should_Need_A_Free_Place ()
    {
        var menu = Create(Owner, Anna).Value;

        Assert.Equal(
            "This menu has no free place. Remove someone or raise the number of people first.",
            menu.AddPerson(Named("Maria"), Resources).Error);
        Assert.Equal(2, menu.People.Count);

        Assert.True(ChangeNumberOfPeople(menu, 3).IsSuccess);
        Assert.True(menu.AddPerson(Named("Maria"), Resources).IsSuccess);
        AssertPeople(menu, (1, Owner), (2, Anna), (3, Named("Maria")));
    }

    [Fact]
    public void Others_Should_Keep_Their_Place_When_Someone_Leaves ()
    {
        var menu = Create(Owner, Named("Maria"), Boris).Value;

        menu.RemovePerson(1);
        menu.RemovePerson(1);
        AssertPeople(menu, (2, Named("Maria")), (3, Boris));
        Assert.Equal(3, menu.NumberOfPeople);
        Assert.Equal(Owner.UserId, menu.OwnerId);

        menu.AddPerson(Anna, Resources);
        AssertPeople(menu, (1, Anna), (2, Named("Maria")), (3, Boris));
    }

    [Fact]
    public void Number_Of_People_Should_Not_Be_Lower_Than_The_People_In_The_Menu ()
    {
        var menu = Create(Owner, Anna, Named("Maria")).Value;

        Assert.Equal("3 people have a place in this menu. Remove 2 of them first.", ChangeNumberOfPeople(menu, 1).Error);
        Assert.Equal(3, menu.NumberOfPeople);

        // Place 3 disappears, so Maria gets the free one.
        menu.RemovePerson(1);
        Assert.True(ChangeNumberOfPeople(menu, 2).IsSuccess);
        AssertPeople(menu, (1, Named("Maria")), (2, Anna));
    }

    [Fact]
    public async Task User_Should_Eat_The_Dishes_Of_Their_Place ()
    {
        var today = DateOnly.FromDateTime(DateTime.Now);
        var lunch = GetRequiredService<IMealOfTheDayTypeFakes>().Lunch;
        var dishFakes = GetRequiredService<IDishFakes>();
        var dishes = Substitute.For<IDishRepository>();
        // Each dish is enough for one person, so the three places get for example Soup, Pie, Soup today and Pie, Soup, Pie tomorrow.
        dishes.GetAsync(default!, default).ReturnsForAnyArgs(
            [dishFakes.Create("Soup", servingSize: 1, mealOfTheDayTypes: [lunch]), dishFakes.Create("Pie", servingSize: 1, mealOfTheDayTypes: [lunch])]);
        var menu = Menu.Create(
            Owner.UserId, DateTime.Now, DateTime.Now.AddDays(1), [Named("Maria"), Anna, Boris], [lunch], Resources).Value;

        IEnumerable<string> Meals (MenuPerson person, int daysFromNow)
        {
            var meals = menu.GetMeals(person.UserId!.Value, today.AddDays(daysFromNow));
            Assert.All(meals, meal => Assert.Equal(lunch, meal.MealOfTheDayType));
            return meals.Select(meal => meal.Dish.Name.Value);
        }

        Assert.Empty(Meals(Anna, 0));

        Assert.True((await menu.GenerateCalendar(dishes, Resources, CancellationToken.None)).IsSuccess);
        // Chance decides which of them comes first.
        var (first, second) = Meals(Boris, 0).Single() == "Soup" ? ("Soup", "Pie") : ("Pie", "Soup");
        Assert.Equal([second], Meals(Anna, 0));
        Assert.Equal([first], Meals(Anna, 1));
        Assert.Equal([first], Meals(Boris, 0));
        Assert.Equal([second], Meals(Boris, 1));
        Assert.Empty(Meals(Anna, -1));
        Assert.Empty(Meals(Anna, 2));
        Assert.Empty(Meals(Owner, 0));

        // The others keep their dishes when someone leaves, and whoever takes the place gets its dishes.
        menu.RemovePerson(2);
        Assert.Empty(Meals(Anna, 0));
        Assert.Equal([first], Meals(Boris, 0));
        menu.AddPerson(Owner, Resources);
        Assert.Equal([second], Meals(Owner, 0));
    }
}
