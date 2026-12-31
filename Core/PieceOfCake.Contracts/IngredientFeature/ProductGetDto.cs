using PieceOfCake.Contracts.AccountFeature;
using PieceOfCake.Contracts.Common;

namespace PieceOfCake.Contracts.IngredientFeature;

public record ProductGetDto : IdNameDto<Guid>, IOwnedDto
{
    /// <summary>
    /// Only the owner, editors, reviewers and administrators see a private product. Everyone sees the others.
    /// </summary>
    public required bool IsPrivate { get; init; }

    /// <summary>
    /// The owner of a private product. Empty for a public one, and when the owner deleted their account.
    /// </summary>
    public required UserNameDto? Owner { get; init; }

    public required bool CanChange { get; init; }
}
