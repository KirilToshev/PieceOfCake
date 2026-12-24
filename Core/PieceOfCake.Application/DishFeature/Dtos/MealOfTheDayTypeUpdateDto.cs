using PieceOfCake.Application.Common.Dtos;

namespace PieceOfCake.Application.DishFeature.Dtos;

public record MealOfTheDayTypeUpdateDto : IdNameDto<Guid>, IUpdateDto
{
}
