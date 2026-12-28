using PieceOfCake.Contracts.Common;

namespace PieceOfCake.Contracts.IngredientFeature;

public record ProductUpdateDto : IdNameDto<Guid>, IUpdateDto
{
}
