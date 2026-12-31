using PieceOfCake.Application.Common.Services;
using PieceOfCake.Core.Common.Enumerations;
using PieceOfCake.Core.Common.Persistence;
using PieceOfCake.Core.DishFeature.Entities;
using PieceOfCake.Core.IngredientFeature.Entities;
using PieceOfCake.Core.MenuFeature.Entities;
using PieceOfCake.Core.MenuFeature.ValueObjects;
using PieceOfCake.Tests.Common;
using PieceOfCake.Tests.Common.Fakes.Interfaces;

namespace PieceOfCake.Application.Tests.Common.Services;

public class CurrentUserTests : TestsBase
{
    private static readonly TestUser _user = new(Guid.NewGuid());
    private static readonly TestUser _editor = _user with { CanEdit = true };
    private static readonly TestUser _admin = _user with { CanEdit = true, IsAdmin = true };

    [Fact]
    public void Dish_Should_Be_Changed_By_Its_Owner_An_Administrator_And_When_Public_With_The_Claim ()
    {
        bool CanChange (ICurrentUser user, Guid? ownerId, bool isPublic)
        {
            var example = GetRequiredService<IDishFakes>().Lunch();
            var dish = Dish.Create(ownerId, "Soup", "Boil.", 2, example.MealOfTheDayTypes, example.Ingredients, Resources).Value;
            if (isPublic)
                dish.MakePublic(Resources, GetRequiredService<IUnitOfWork>());

            return user.CanChange(dish);
        }

        foreach (var isPublic in new[] { false, true })
        {
            Assert.True(CanChange(_user, _user.Id, isPublic));
            foreach (var ownerId in new Guid?[] { Guid.NewGuid(), null })
                Assert.Equal(
                    (false, isPublic, true),
                    (CanChange(_user, ownerId, isPublic), CanChange(_editor, ownerId, isPublic), CanChange(_admin, ownerId, isPublic)));
        }
    }

    [Fact]
    public void Dish_Should_Be_Reviewed_By_Reviewers_And_Asked_For_By_Its_Owner ()
    {
        var reviewer = _user with { CanReview = true };
        string Rights (ICurrentUser user, Guid? ownerId, string state)
        {
            var example = GetRequiredService<IDishFakes>().Lunch();
            var dish = Dish.Create(ownerId, "Soup", "Boil.", 2, example.MealOfTheDayTypes, example.Ingredients, Resources).Value;
            if (state == "waiting")
                dish.SubmitForApproval(DateTimeOffset.UtcNow);
            if (state == "public")
                dish.MakePublic(Resources, GetRequiredService<IUnitOfWork>());

            return string.Join(' ', new (string Name, bool IsAllowed)[]
            {
                ("see", user.CanSee(dish)), ("ask", user.CanAskForApproval(dish)), ("review", user.CanSeeReview(dish)),
                ("approve", user.CanApprove(dish)), ("reject", user.CanReject(dish)), ("keep", user.KeepsReview(dish))
            }.Where(x => x.IsAllowed).Select(x => x.Name));
        }

        var other = Guid.NewGuid();
        foreach (var (user, ownerId, draft, waiting, isPublic) in new (ICurrentUser, Guid?, string, string, string)[]
        {
            (_user, _user.Id, "see ask review", "see ask review", "see ask review"),
            (_user, other, "", "", "see"),
            // Also their own dishes.
            (reviewer, _user.Id, "see ask review", "see ask review approve reject", "see ask review reject"),
            (reviewer, other, "", "see review approve reject", "see review reject"),
            (reviewer, null, "", "see review approve reject", "see review"),
            // Their own public dish needs no new review after a change.
            (_editor, _user.Id, "see ask review", "see ask review", "see ask review keep"),
            (_editor, other, "", "", "see keep"),
            (_admin, other, "see ask review keep", "see ask review approve reject keep", "see ask review reject keep"),
            (_admin, null, "see ask review keep", "see ask review approve reject keep", "see ask review keep")
        })
            Assert.Equal(
                (draft, waiting, isPublic),
                (Rights(user, ownerId, "draft"), Rights(user, ownerId, "waiting"), Rights(user, ownerId, "public")));
    }

    [Fact]
    public async Task Private_Product_Should_Be_Seen_And_Changed_By_Its_Owner_And_Editors_But_Only_Seen_By_Reviewers ()
    {
        var reviewer = _user with { CanReview = true };
        async Task<string> Rights (ICurrentUser user, Guid? ownerId, Visibility visibility)
        {
            var product = (await Product.CreateAsync(
                ownerId, "Tahini", visibility, Resources, GetRequiredService<IUnitOfWork>(), CancellationToken.None)).Value;
            return $"{(user.CanSee(product) ? "see" : "-")} {(user.CanChange(product) ? "change" : "-")}";
        }

        Assert.Equal("see change", await Rights(_user, _user.Id, Visibility.Private));
        // Others use a public product too.
        Assert.Equal("see -", await Rights(_user, _user.Id, Visibility.Public));
        foreach (var ownerId in new Guid?[] { Guid.NewGuid(), null })
            foreach (var (user, ofPrivate, ofPublic) in new (ICurrentUser, string, string)[]
            {
                (_user, "- -", "see -"), (reviewer, "see -", "see -"), (_editor, "see change", "see change"), (_admin, "see change", "see change")
            })
                Assert.Equal((ofPrivate, ofPublic), (await Rights(user, ownerId, Visibility.Private), await Rights(user, ownerId, Visibility.Public)));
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
