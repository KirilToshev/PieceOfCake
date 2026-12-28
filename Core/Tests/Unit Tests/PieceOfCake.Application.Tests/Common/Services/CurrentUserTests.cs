using PieceOfCake.Application.Common.Services;
using PieceOfCake.Core.DishFeature.Entities;
using PieceOfCake.Core.MenuFeature.Entities;
using PieceOfCake.Core.MenuFeature.ValueObjects;
using PieceOfCake.Tests.Common.Fakes.Interfaces;

namespace PieceOfCake.Application.Tests.Common.Services;

public class CurrentUserTests : TestsBase
{
    private static readonly TestUser _user = new(Guid.NewGuid());
    private static readonly TestUser _editor = _user with { CanEdit = true };
    private static readonly TestUser _admin = _user with { CanEdit = true, IsAdmin = true };

    [Fact]
    public void Dish_Should_Only_Be_Changed_By_Its_Owner_Or_With_The_Claim ()
    {
        bool CanChange (ICurrentUser user, Guid? ownerId)
        {
            var example = GetRequiredService<IDishFakes>().Lunch();
            return user.CanChange(Dish.Create(ownerId, "Soup", "Boil.", 2, example.MealOfTheDayTypes, example.Ingredients, Resources).Value);
        }

        Assert.True(CanChange(_user, _user.Id));
        foreach (var ownerId in new Guid?[] { Guid.NewGuid(), null })
            Assert.Equal((false, true, true), (CanChange(_user, ownerId), CanChange(_editor, ownerId), CanChange(_admin, ownerId)));
    }

    [Fact]
    public void Menu_Should_Only_Be_Changed_By_Its_Owner_Or_An_Administrator ()
    {
        bool CanChange (ICurrentUser user, Guid? ownerId) =>
            user.CanChange(Menu.Create(ownerId, DateTime.Now, DateTime.Now, [MenuPerson.ForUser(Guid.NewGuid())],
                [GetRequiredService<IMealOfTheDayTypeFakes>().Lunch], Resources).Value);

        Assert.True(CanChange(_user, _user.Id));
        foreach (var ownerId in new Guid?[] { Guid.NewGuid(), null })
            Assert.Equal((false, false, true), (CanChange(_user, ownerId), CanChange(_editor, ownerId), CanChange(_admin, ownerId)));
    }
}
