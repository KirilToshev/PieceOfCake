using PieceOfCake.Core.MenuFeature.Entities;
using PieceOfCake.Core.MenuFeature.ValueObjects;
using PieceOfCake.Tests.Common.Fakes.Interfaces;

namespace PieceOfCake.Core.Tests.MenuFeature.Entities;

public class MenuPeopleTests : TestsBase
{
    private static readonly Guid Owner = Guid.NewGuid();
    private static readonly Guid Anna = Guid.NewGuid();
    private static readonly Guid Boris = Guid.NewGuid();
    private static readonly Guid Carla = Guid.NewGuid();

    private Menu NewMenu (Guid? ownerId, params Guid[] people)
    {
        var mealType = GetRequiredService<IMealOfTheDayTypeFakes>().Lunch;
        var menu = Menu.Create(ownerId, DateTime.Now, DateTime.Now, 3, [mealType], Resources).Value;
        Assert.True(menu.LinkPeople(people, Resources).IsSuccess);
        return menu;
    }

    private CSharpFunctionalExtensions.Result<Menu> ChangeNumberOfPeople (Menu menu, ushort numberOfPeople) =>
        menu.Update(DateTime.Now, DateTime.Now, numberOfPeople, menu.MealOfTheDayTypes, Resources);

    [Fact]
    public void Owner_Should_Get_The_First_Place ()
    {
        Assert.Equal([new MenuPerson(1, Owner)], NewMenu(Owner).People);
        Assert.Empty(NewMenu(null).People);
    }

    [Fact]
    public void People_Should_Get_The_Free_Places () =>
        Assert.Equal([new MenuPerson(1, Owner), new MenuPerson(2, Anna), new MenuPerson(3, Boris)], NewMenu(Owner, Anna, Boris).People);

    [Fact]
    public void People_Should_Be_Linked_Once ()
    {
        var menu = NewMenu(Owner, Anna);

        Assert.True(menu.LinkPeople([Anna, Owner, Boris, Boris], Resources).IsSuccess);

        Assert.Equal([new MenuPerson(1, Owner), new MenuPerson(2, Anna), new MenuPerson(3, Boris)], menu.People);
    }

    [Fact]
    public void Nobody_Should_Be_Linked_When_They_Do_Not_All_Fit ()
    {
        var menu = NewMenu(Owner, Anna);

        var result = menu.LinkPeople([Boris, Carla], Resources);

        Assert.Equal("There are not enough places in this menu. Places: 3, free: 1.", result.Error);
        Assert.Equal([new MenuPerson(1, Owner), new MenuPerson(2, Anna)], menu.People);
    }

    [Fact]
    public void Others_Should_Keep_Their_Place_When_Someone_Leaves ()
    {
        var menu = NewMenu(Owner, Anna, Boris);

        menu.UnlinkPeople([Owner, Anna, Carla]);
        Assert.Equal([new MenuPerson(3, Boris)], menu.People);
        Assert.Equal(Owner, menu.OwnerId);

        menu.LinkPeople([Carla], Resources);
        Assert.Equal([new MenuPerson(3, Boris), new MenuPerson(1, Carla)], menu.People);
    }

    [Fact]
    public void Number_Of_People_Should_Not_Be_Lower_Than_The_Linked_People ()
    {
        var menu = NewMenu(Owner, Anna, Boris);

        Assert.Equal("3 people are linked to this menu. Remove 2 of them first.", ChangeNumberOfPeople(menu, 1).Error);
        Assert.Equal(3, menu.NumberOfPeople);

        // Place 3 disappears, so Boris gets the free one.
        menu.UnlinkPeople([Owner]);
        Assert.True(ChangeNumberOfPeople(menu, 2).IsSuccess);
        Assert.Equal([new MenuPerson(2, Anna), new MenuPerson(1, Boris)], menu.People);
    }
}
