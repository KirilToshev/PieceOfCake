using PieceOfCake.Application.Common.Dtos;

namespace PieceOfCake.Application.IngredientFeature.Dtos;

public record ProductUpdateDto : IdNameDto<Guid>, IUpdateDto
{
}
