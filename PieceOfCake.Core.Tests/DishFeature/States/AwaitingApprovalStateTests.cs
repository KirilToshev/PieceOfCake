using CSharpFunctionalExtensions;
using NSubstitute;
using PieceOfCake.Core.DishFeature.States;

namespace PieceOfCake.Core.Tests.DishFeature.States;
public class AwaitingApprovalStateTests : TestsBase
{
    private readonly AwaitingApprovalState _awaitingApproval;

    public AwaitingApprovalStateTests ()
    {
        _awaitingApproval = new AwaitingApprovalState(Resources);
    }

    [Fact]
    public void AwaitingApprovalState_To_Active_Is_Allowed ()
    {
        var callbackMock = Substitute.For<Func<Result>>();
        callbackMock.Invoke().Returns(Result.Success());

        var result = _awaitingApproval.Active(() => callbackMock());
        callbackMock.Received(1).Invoke();
        Assert.Equal(Core.DishFeature.Enumerations.DishState.Active, result.Value.State);
    }

    [Fact]
    public void AwaitingApprovalState_To_Active_Should_Fail_If_Callback_Is_Error ()
    {
        var callbackMock = Substitute.For<Func<Result>>();
        callbackMock.Invoke().Returns(Result.Failure("Error"));

        var result = _awaitingApproval.Active(() => callbackMock());
        callbackMock.Received(1).Invoke();
        Assert.True(result.IsFailure);
        Assert.Equal("Error", result.Error);
    }

    [Fact]
    public void AwaitingApprovalState_To_AwaitingApproval_Is_Allowed ()
    {
        var callbackMock = Substitute.For<Func<Result>>();
        callbackMock.Invoke().Returns(Result.Success());

        var result = _awaitingApproval.AwaitingApproval(() => callbackMock());
        callbackMock.Received(1).Invoke();
        Assert.Equal(Core.DishFeature.Enumerations.DishState.AwaitingApproval, result.Value.State);
    }

    [Fact]
    public void AwaitingApprovalState_To_Draft_Is_Allowed ()
    {
        var callbackMock = Substitute.For<Func<Result>>();
        callbackMock.Invoke().Returns(Result.Success());

        var result = _awaitingApproval.Draft(() => callbackMock());
        callbackMock.Received(1).Invoke();
        Assert.Equal(Core.DishFeature.Enumerations.DishState.Draft, result.Value.State);
    }

    [Fact]
    public void AwaitingApprovalState_To_Rejected_Is_Allowed ()
    {
        var callbackMock = Substitute.For<Func<Result>>();
        callbackMock.Invoke().Returns(Result.Success());

        var result = _awaitingApproval.Rejected(() => callbackMock());
        callbackMock.Received(1).Invoke();
        Assert.Equal(Core.DishFeature.Enumerations.DishState.Rejected, result.Value.State);
    }
}
