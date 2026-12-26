using PieceOfCake.Core.MenuFeature.Entities;
using PieceOfCake.Core.MenuFeature.ValueObjects;
using PieceOfCake.Tests.Common.Fakes.Interfaces;

namespace PieceOfCake.Core.Tests.MenuFeature.Entities;

public class MenuPeopleTests : TestsBase
{
    private static readonly Guid Owner = Guid.NewGuid();
    private static readonly Guid Anna = Guid.NewGuid();
    private static readonly Guid Boris = Guid.NewGuid();

    private static readonly Dictionary<Guid, string> Emails = new()
    {
        [Owner] = "owner@example.com", [Anna] = "anna@example.com", [Boris] = "boris@example.com"
    };

    private Menu NewMenu (Guid? ownerId) =>
        Menu.Create(ownerId, DateTime.Now, DateTime.Now, 3, [GetRequiredService<IMealOfTheDayTypeFakes>().Lunch], Resources).Value;

    private CSharpFunctionalExtensions.Result<Menu> ChangeNumberOfPeople (Menu menu, ushort numberOfPeople) =>
        menu.Update(DateTime.Now, DateTime.Now, numberOfPeople, menu.MealOfTheDayTypes, Emails, Resources);

    [Fact]
    public void Owner_Should_Get_The_First_Place ()
    {
        Assert.Equal([new MenuPerson(1, Owner)], NewMenu(Owner).People);
        Assert.Empty(NewMenu(null).People);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(4)]
    public void Place_Should_Exist (ushort place)
    {
        var menu = NewMenu(Owner);

        var result = menu.LinkPerson(place, Anna, Resources);

        Assert.Equal($"This menu has no place {place}. Its places are 1 to 3.", result.Error);
        Assert.Equal([new MenuPerson(1, Owner)], menu.People);
    }

    [Fact]
    public void Place_Should_Have_One_Person ()
    {
        var menu = NewMenu(Owner);

        var result = menu.LinkPerson(1, Anna, Resources);

        Assert.Equal("Place 1 is already taken. Remove or move that person first.", result.Error);
        Assert.Equal([new MenuPerson(1, Owner)], menu.People);
    }

    [Fact]
    public void Person_Should_Have_One_Place ()
    {
        var menu = NewMenu(Owner);

        Assert.True(menu.LinkPerson(3, Anna, Resources).IsSuccess);
        Assert.True(menu.LinkPerson(3, Anna, Resources).IsSuccess);
        Assert.Equal([new MenuPerson(1, Owner), new MenuPerson(3, Anna)], menu.People);

        Assert.True(menu.LinkPerson(2, Anna, Resources).IsSuccess);
        Assert.Equal([new MenuPerson(1, Owner), new MenuPerson(2, Anna)], menu.People);
    }

    [Fact]
    public void Owner_Should_Be_Able_To_Leave_The_Menu ()
    {
        var menu = NewMenu(Owner);

        menu.UnlinkPerson(1);
        menu.UnlinkPerson(1);

        Assert.Empty(menu.People);
        Assert.Equal(Owner, menu.OwnerId);
    }

    [Fact]
    public void Number_Of_People_Should_Not_Drop_Below_A_Taken_Place ()
    {
        var menu = NewMenu(Owner);
        menu.LinkPerson(3, Anna, Resources);
        menu.LinkPerson(2, Boris, Resources);

        Assert.Equal(
            "These people would lose their place in the menu: boris@example.com (2), anna@example.com (3). Remove or move them first.",
            ChangeNumberOfPeople(menu, 1).Error);
        Assert.Equal(3, menu.NumberOfPeople);

        menu.UnlinkPerson(2);
        menu.LinkPerson(2, Anna, Resources);
        Assert.True(ChangeNumberOfPeople(menu, 2).IsSuccess);
        Assert.Equal([new MenuPerson(1, Owner), new MenuPerson(2, Anna)], menu.People);
    }
}
