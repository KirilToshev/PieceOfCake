using PieceOfCake.Application.IngredientFeature.Dtos.Mapping;
using PieceOfCake.Contracts.DishFeature;
using PieceOfCake.Core.Common.Enumerations;
using PieceOfCake.Core.DishFeature.Entities;

namespace PieceOfCake.Application.DishFeature.Dtos.Mapping;
public static class DishMapping
{
    public static DishDto MapToGetDto(this Dish entity, bool isOwn, bool canChange, DishReviewDto? review)
    {
        return new DishDto
        {
            Id = entity.Id,
            Name = entity.Name,
            Description = entity.Description,
            ServingSize = entity.ServingSize,
            DishState = review is null ? null : entity.DishState.State.ToString(),
            IsPrivate = entity.Visibility == Visibility.Private,
            IsOwn = isOwn,
            CanChange = canChange,
            Review = review,
            MealOfTheDayTypes = entity.MealOfTheDayTypes.InOrder().Select(mt => mt.MapToGetDto()),
            Ingredients = entity.Ingredients.Select(i => i.MapToGetDto()),
            PictureIds = [.. entity.Pictures.Select(x => x.Id)]
        };
    }
}
