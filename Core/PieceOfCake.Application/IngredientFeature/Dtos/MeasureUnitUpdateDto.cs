using PieceOfCake.Application.Common.Dtos;

namespace PieceOfCake.Application.IngredientFeature.Dtos;

public record MeasureUnitUpdateDto : IdNameDto<Guid>, IUpdateDto
{
}
