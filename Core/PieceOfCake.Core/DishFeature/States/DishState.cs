using CSharpFunctionalExtensions;
using PieceOfCake.Core.Common.Resources;

namespace PieceOfCake.Core.DishFeature.States;

public abstract class DishState
{
    public abstract Enumerations.DishState State { get; }
    public abstract Result<DishState> Draft (Func<Result> callback);
    public abstract Result<DishState> AwaitingApproval (Func<Result> callback);
    public abstract Result<DishState> Rejected (Func<Result> callback);
    public abstract Result<DishState> Active (Func<Result> callback);

    /// <summary>
    /// Rebuilds a stored state.
    /// </summary>
    internal static DishState Restore (Enumerations.DishState state, IResources resources) => state switch
    {
        Enumerations.DishState.Draft => new DraftState(resources),
        Enumerations.DishState.AwaitingApproval => new AwaitingApprovalState(resources),
        Enumerations.DishState.Rejected => new RejectedState(resources),
        Enumerations.DishState.Active => new ActiveState(resources),
        _ => throw new ArgumentOutOfRangeException(nameof(state), state, null)
    };
}
