using PieceOfCake.Application.IngredientFeature.Dtos.Mapping;
using PieceOfCake.Contracts.DishFeature;
using PieceOfCake.Core.DishFeature.Entities;
using PieceOfCake.Core.DishFeature.Enumerations;

namespace PieceOfCake.Application.DishFeature.Dtos.Mapping;
public static class DishMapping
{
    public static DishDto MapToGetDto(this Dish entity, bool canChange)
    {
        return new DishDto
        {
            Id = entity.Id,
            Name = entity.Name,
            Description = entity.Description,
            ServingSize = entity.ServingSize,
            DishState = entity.DishState.State.ToString(),
            IsPrivate = entity.Visibility == DishVisibility.Private,
            CanChange = canChange,
            MealOfTheDayTypes = entity.MealOfTheDayTypes.InOrder().Select(mt => mt.MapToGetDto()),
            Ingredients = entity.Ingredients.Select(i => i.MapToGetDto())
        };
    }
}
