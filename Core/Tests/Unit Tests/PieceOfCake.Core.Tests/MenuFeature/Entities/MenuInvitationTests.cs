using PieceOfCake.Core.MenuFeature.Entities;
using PieceOfCake.Core.MenuFeature.Specifications;
using PieceOfCake.Core.MenuFeature.ValueObjects;
using PieceOfCake.Tests.Common.Fakes.Interfaces;

namespace PieceOfCake.Core.Tests.MenuFeature.Entities;

public class MenuInvitationTests : TestsBase
{
    private const string NotFound = "This invitation doesn't work anymore. It was used or cancelled, or it is older than 7 days. Ask for a new one.";

    private static readonly DateTimeOffset Now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid Owner = Guid.NewGuid();
    private static readonly Guid Anna = Guid.NewGuid();

    private readonly Menu _menu;

    /// <summary>
    /// The owner has place 1, Maria place 2, and places 3 and 4 are free.
    /// </summary>
    public MenuInvitationTests ()
    {
        _menu = Menu.Create(
            Owner, DateTime.Now, DateTime.Now, [MenuPerson.ForUser(Owner), Named("Maria")],
            [GetRequiredService<IMealOfTheDayTypeFakes>().Lunch], Resources, numberOfPeople: 4).Value;
    }

    private MenuPerson Named (string name) => MenuPerson.Create(null, name, Resources).Value;

    private string Invite (ushort place) => _menu.Invite(place, Now, Resources).Value;

    private void AssertPeople (params (int Place, Guid? UserId, string? Name)[] expected) =>
        Assert.Equal(expected, _menu.People.OrderBy(x => x.Place).Select(x => ((int)x.Place, x.UserId, x.Name?.Value)));

    private void AssertInvited (params int[] places) =>
        Assert.Equal(places, _menu.Invitations.Select(x => (int)x.Place).Order());

    [Theory]
    [InlineData(2)]
    [InlineData(4)]
    public void Invited_User_Should_Get_The_Place_Once (ushort place)
    {
        var code = Invite(place);

        Assert.True(_menu.AcceptInvitation(code, Anna, Now, Resources).IsSuccess);

        AssertPeople(place == 2 ? [(1, Owner, null), (2, Anna, null)] : [(1, Owner, null), (2, null, "Maria"), (4, Anna, null)]);
        AssertInvited();
        Assert.Equal(NotFound, _menu.AcceptInvitation(code, Guid.NewGuid(), Now, Resources).Error);
    }

    [Fact]
    public void Invitation_Should_Work_For_Seven_Days ()
    {
        var code = Invite(3);
        var end = Now.AddDays(7);

        Assert.Null(_menu.FindInvitation(code, end));
        Assert.Equal(NotFound, _menu.AcceptInvitation(code, Anna, end, Resources).Error);
        Assert.Equal(3, _menu.FindInvitation(code, end.AddSeconds(-1))!.Place);
        Assert.True(_menu.AcceptInvitation(code, Anna, end.AddSeconds(-1), Resources).IsSuccess);
    }

    [Fact]
    public void Only_The_Newest_Code_Of_A_Place_Should_Work ()
    {
        string first = Invite(3), other = Invite(4), second = Invite(3);

        AssertInvited(3, 4);
        Assert.Null(_menu.FindInvitation(first, Now));
        Assert.Null(_menu.FindInvitation("", Now));
        Assert.Equal(3, _menu.FindInvitation(second, Now)!.Place);
        Assert.Equal(4, _menu.FindInvitation(other, Now)!.Place);

        _menu.CancelInvitation(3);
        AssertInvited(4);
        Assert.Null(_menu.FindInvitation(second, Now));
    }

    [Fact]
    public void Menu_Should_Not_Keep_The_Code ()
    {
        var code = Invite(3);

        Assert.Matches("^[0-9a-f]{32}$", code);
        Assert.NotEqual(code, Invite(4));
        Assert.All(_menu.Invitations, x => Assert.DoesNotContain(code, x.CodeHash, StringComparison.OrdinalIgnoreCase));
        Assert.True(new MenuWithInvitationSpecification(code).IsSatisfiedBy(_menu));
        Assert.False(new MenuWithInvitationSpecification("wrong").IsSatisfiedBy(_menu));
    }

    [Fact]
    public void Place_Should_Exist_And_Not_Belong_To_A_User ()
    {
        foreach (var (place, expected) in new (ushort, string)[]
        {
            (0, "This menu has no place 0."), (5, "This menu has no place 5."), (1, "This place already belongs to someone with an account.")
        })
            Assert.Equal(expected, _menu.Invite(place, Now, Resources).Error);

        AssertInvited();
    }

    [Fact]
    public void Someone_In_The_Menu_Should_Not_Use_Up_An_Invitation ()
    {
        var code = Invite(2);

        Assert.StartsWith("You already have a place in this menu.", _menu.AcceptInvitation(code, Owner, Now, Resources).Error);

        AssertPeople((1, Owner, null), (2, null, "Maria"));
        Assert.True(_menu.AcceptInvitation(code, Anna, Now, Resources).IsSuccess);
    }

    [Fact]
    public void Other_People_Should_Get_A_Place_Without_An_Invitation_First ()
    {
        Invite(3);

        _menu.AddPerson(Named("Ivan"), Resources);
        AssertPeople((1, Owner, null), (2, null, "Maria"), (4, null, "Ivan"));
        AssertInvited(3);

        // Nothing else is free. The link may not take the place away from Boris later.
        _menu.AddPerson(Named("Boris"), Resources);
        AssertPeople((1, Owner, null), (2, null, "Maria"), (3, null, "Boris"), (4, null, "Ivan"));
        AssertInvited();
    }

    [Fact]
    public void Invitation_Should_End_With_Its_Person_Or_Place ()
    {
        Invite(2);
        Invite(3);
        Invite(4);

        _menu.RemovePerson(2);
        AssertInvited(3, 4);

        Assert.True(_menu.Update(DateTime.Now, DateTime.Now, 3, _menu.MealOfTheDayTypes, Resources, "Holiday").IsSuccess);
        AssertInvited(3);
    }
}
