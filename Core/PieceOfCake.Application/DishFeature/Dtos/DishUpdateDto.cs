using PieceOfCake.Application.Common.Dtos;

namespace PieceOfCake.Application.DishFeature.Dtos;

public record DishUpdateDto : DishCreateDto, IUpdateDto
{
    public required Guid Id { get; init; }
}
