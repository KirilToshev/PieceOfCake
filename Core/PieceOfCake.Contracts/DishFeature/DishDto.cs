using PieceOfCake.Contracts.Common;
using PieceOfCake.Contracts.IngredientFeature;

namespace PieceOfCake.Contracts.DishFeature;

public record DishDto : IdNameDto<Guid>, IOwnedDto
{
    public required string Description { get; init; }
    public required int ServingSize { get; init; }
    public required IEnumerable<MealOfTheDayTypeDto> MealOfTheDayTypes { get; init; }

    /// <summary>
    /// Where the dish is in the review. Only for people who get the <see cref="Review"/> too.
    /// </summary>
    public string? DishState { get; init; }

    /// <summary>
    /// Most people can't see a private dish. Everyone can see the others.
    /// </summary>
    public required bool IsPrivate { get; init; }

    /// <summary>
    /// Whether the user who asked added this dish. Administrators and editors can also change dishes of others.
    /// </summary>
    public required bool IsOwn { get; init; }

    public required bool CanChange { get; init; }

    /// <summary>
    /// Empty for everyone who isn't the owner, a reviewer or an administrator.
    /// </summary>
    public DishReviewDto? Review { get; init; }

    public required IEnumerable<IngredientDto> Ingredients { get; init; }

    /// <summary>
    /// In their order. The first one is for lists.
    /// </summary>
    public required IReadOnlyList<Guid> PictureIds { get; init; }
}
