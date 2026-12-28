using PieceOfCake.Contracts.Common;

namespace PieceOfCake.Contracts.DishFeature;

public record DishUpdateDto : DishCreateDto, IUpdateDto
{
    public required Guid Id { get; init; }
}
