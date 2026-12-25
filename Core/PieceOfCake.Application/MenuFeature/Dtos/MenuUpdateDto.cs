using PieceOfCake.Application.Common.Dtos;

namespace PieceOfCake.Application.MenuFeature.Dtos;

public record MenuUpdateDto : MenuCreateDto, IUpdateDto
{
    public required Guid Id { get; init; }
}
