using NSubstitute;
using PieceOfCake.Application.Common.Services;
using PieceOfCake.Core.Common.Entities;

namespace PieceOfCake.Application.Tests.Common.Services;

public class CurrentUserTests : TestsBase
{
    private static readonly Guid _userId = Guid.NewGuid();

    public static TheoryData<Guid?, bool, bool> Owners => new()
    {
        // Owner, administrator, expected
        { _userId, false, true },
        { Guid.NewGuid(), false, false },
        { null, false, false },
        { Guid.NewGuid(), true, true },
        { null, true, true }
    };

    [Theory]
    [MemberData(nameof(Owners))]
    public void Item_Should_Only_Be_Changed_By_Owner_Or_Administrator (Guid? ownerId, bool isAdmin, bool expected)
    {
        var item = Substitute.For<IOwned>();
        item.OwnerId.Returns(ownerId);
        ICurrentUser user = new TestUser(_userId, isAdmin);

        Assert.Equal(expected, user.CanChange(item));
    }
}
