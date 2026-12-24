using CSharpFunctionalExtensions;
using NSubstitute;
using PieceOfCake.Core.DishFeature.States;

namespace PieceOfCake.Core.Tests.DishFeature.States;
public class ActiveStateTests : TestsBase
{
    private readonly ActiveState _activeState;

    public ActiveStateTests ()
    {
        _activeState = new ActiveState(Resources);
    }

    [Fact]
    public void ActiveState_To_Active_Is_Allowed()
    {
        var callbackMock = Substitute.For<Func<Result>>();
        callbackMock.Invoke().Returns(Result.Success());

        var result = _activeState.Active(() => callbackMock());
        callbackMock.Received(1).Invoke();
        Assert.Equal(Core.DishFeature.Enumerations.DishState.Active, result.Value.State);
    }

    [Fact]
    public void ActiveState_To_Active_Should_Fail_If_Callback_Is_Error ()
    {
        var callbackMock = Substitute.For<Func<Result>>();
        callbackMock.Invoke().Returns(Result.Failure("Error"));

        var result = _activeState.Active(() => callbackMock());
        callbackMock.Received(1).Invoke();
        Assert.True(result.IsFailure);
        Assert.Equal("Error", result.Error);
    }

    [Fact]
    public void ActiveState_To_AwaitingApproval_Is_Forbidden()
    {
        var callbackMock = Substitute.For<Func<Result>>();
        callbackMock.Invoke().Returns(Result.Success());

        var result = _activeState.AwaitingApproval(() => callbackMock());
        callbackMock.DidNotReceive().Invoke();
        Assert.True(result.IsFailure);
    }

    [Fact]
    public void ActiveState_To_Draft_Is_Allowed ()
    {
        var callbackMock = Substitute.For<Func<Result>>();
        callbackMock.Invoke().Returns(Result.Success());

        var result = _activeState.Draft(() => callbackMock());
        callbackMock.Received(1).Invoke();
        Assert.Equal(Core.DishFeature.Enumerations.DishState.Draft, result.Value.State);
    }

    [Fact]
    public void ActiveState_To_Rejected_Is_Allowed ()
    {
        var callbackMock = Substitute.For<Func<Result>>();
        callbackMock.Invoke().Returns(Result.Success());

        var result = _activeState.Rejected(() => callbackMock());
        callbackMock.Received(1).Invoke();
        Assert.Equal(Core.DishFeature.Enumerations.DishState.Rejected, result.Value.State);
    }
}
