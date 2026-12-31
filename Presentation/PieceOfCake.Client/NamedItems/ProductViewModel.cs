using Microsoft.Extensions.Localization;
using PieceOfCake.Client.Accounts;
using PieceOfCake.Client.Api;
using PieceOfCake.Client.Texts;
using PieceOfCake.Contracts.IngredientFeature;

namespace PieceOfCake.Client.NamedItems;

public class ProductViewModel(ApiClient api, Session session, IStringLocalizer<AppTexts> texts, ProductGetDto product)
    : NamedItemViewModel(api, texts, $"{ProductListViewModel.Url}/{product.Id}", product, product.CanChange)
{
    public bool IsPrivate { get; } = product.IsPrivate;

    /// <summary>
    /// A private product of the user. For public ones, it doesn't matter who added them.
    /// </summary>
    public bool IsOwn { get; } = product.Owner is not null && product.Owner.Id == session.User?.Id;

    /// <summary>
    /// Whose private product this is, when it isn't the user's own.
    /// </summary>
    public override string? Note { get; } =
        !product.IsPrivate || product.Owner?.Id == session.User?.Id ? null
        : product.Owner is null ? texts["NoOwner"].Value
        : texts["Owner", product.Owner.Name].Value;
}
