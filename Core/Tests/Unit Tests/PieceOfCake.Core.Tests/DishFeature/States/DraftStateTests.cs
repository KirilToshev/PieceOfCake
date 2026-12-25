using CSharpFunctionalExtensions;
using NSubstitute;
using PieceOfCake.Core.DishFeature.States;

namespace PieceOfCake.Core.Tests.DishFeature.States;
public class DraftStateTests : TestsBase
{
    private readonly DraftState _activeState;

    public DraftStateTests ()
    {
        _activeState = new DraftState(Resources);
    }

    [Fact]
    public void DraftState_To_Active_Is_Forbidden ()
    {
        var callbackMock = Substitute.For<Func<Result>>();
        callbackMock.Invoke().Returns(Result.Success());

        var result = _activeState.Active(() => callbackMock());
        callbackMock.DidNotReceive().Invoke();
        Assert.True(result.IsFailure);
    }

    [Fact]
    public void DraftState_To_AwaitingApproval_Is_Allowed ()
    {
        var callbackMock = Substitute.For<Func<Result>>();
        callbackMock.Invoke().Returns(Result.Success());

        var result = _activeState.AwaitingApproval(() => callbackMock());
        callbackMock.Received(1).Invoke();
        Assert.Equal(Core.DishFeature.Enumerations.DishState.AwaitingApproval, result.Value.State);
    }

    [Fact]
    public void DraftState_To_AwaitingApproval_Should_Fail_If_Callback_Is_Error ()
    {
        var callbackMock = Substitute.For<Func<Result>>();
        callbackMock.Invoke().Returns(Result.Failure("Error"));

        var result = _activeState.AwaitingApproval(() => callbackMock());
        callbackMock.Received(1).Invoke();
        Assert.True(result.IsFailure);
        Assert.Equal("Error", result.Error);
    }

    [Fact]
    public void DraftState_To_Draft_Is_Allowed ()
    {
        var callbackMock = Substitute.For<Func<Result>>();
        callbackMock.Invoke().Returns(Result.Success());

        var result = _activeState.Draft(() => callbackMock());
        callbackMock.Received(1).Invoke();
        Assert.Equal(Core.DishFeature.Enumerations.DishState.Draft, result.Value.State);
    }

    [Fact]
    public void DraftState_To_Rejected_Is_Forbidden ()
    {
        var callbackMock = Substitute.For<Func<Result>>();
        callbackMock.Invoke().Returns(Result.Success());

        var result = _activeState.Rejected(() => callbackMock());
        callbackMock.DidNotReceive().Invoke();
        Assert.True(result.IsFailure);
    }
}
