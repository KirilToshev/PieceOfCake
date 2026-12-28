namespace PieceOfCake.Contracts.Common;

public record IdDto<TId>
{
    public required TId Id { get; init; }
}
