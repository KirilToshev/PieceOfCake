using PieceOfCake.Contracts.Common;

namespace PieceOfCake.Contracts.DishFeature;

public record MealOfTheDayTypeUpdateDto : IdNameDto<Guid>, IUpdateDto
{
}
