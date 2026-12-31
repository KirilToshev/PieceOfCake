using PieceOfCake.Application.Common.Services;
using PieceOfCake.Tests.Common;

namespace PieceOfCake.Application.Tests;
public class TestsBase : TestsCommon
{
    public TestsBase () : base(new ServicesRegistration().Register)
    {
    }

    /// <summary>
    /// An administrator, who may change everything. Tests about owners use other users.
    /// </summary>
    protected ICurrentUser CurrentUser { get; } = new TestUser(Guid.NewGuid(), IsAdmin: true, CanEdit: true, CanReview: true);

    protected record TestUser(Guid Id, bool IsAdmin = false, bool CanEdit = false, bool CanReview = false) : ICurrentUser;
}
