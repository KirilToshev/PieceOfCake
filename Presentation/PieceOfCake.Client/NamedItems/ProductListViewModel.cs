using CSharpFunctionalExtensions;
using Microsoft.Extensions.Localization;
using PieceOfCake.Client.Accounts;
using PieceOfCake.Client.Api;
using PieceOfCake.Client.Texts;
using PieceOfCake.Contracts.IngredientFeature;

namespace PieceOfCake.Client.NamedItems;

/// <summary>
/// The products in two sections. The private ones come first, because the public ones are a long list.
/// </summary>
public class ProductListViewModel(ApiClient api, Session session, IStringLocalizer<AppTexts> texts)
    : NamedItemListViewModel(api, session, texts, Url)
{
    internal const string Url = "api/products";

    private readonly ApiClient _api = api;
    private readonly Session _session = session;
    private readonly IStringLocalizer<AppTexts> _texts = texts;

    public override IReadOnlyList<NamedItemGroup> Groups
    {
        get
        {
            var products = Items.Cast<ProductViewModel>().ToLookup(x => x.IsPrivate);
            NamedItemGroup[] groups =
            [
                // People look for their own ones first. The rest stays sorted by name.
                new(_texts["PrivateProducts"], _texts["PrivateProductsHelp"], [.. products[true].OrderByDescending(x => x.IsOwn)]),
                new(_texts["PublicProducts"], Help: null, [.. products[false]])
            ];
            return [.. groups.Where(x => x.Items.Count > 0)];
        }
    }

    protected override async Task<Result<IReadOnlyList<NamedItemViewModel>, ApiError>> GetItemsAsync(CancellationToken cancellationToken) =>
        await _api.GetAsync<ProductGetDto[]>(Url, cancellationToken).Map(products => (IReadOnlyList<NamedItemViewModel>)[.. products.Select(NewProduct)]);

    protected override Task<Result<NamedItemViewModel, ApiError>> AddItemAsync(string name) =>
        _api.PostAsync<ProductGetDto>(Url, new ProductCreateDto { Name = name }).Map(product =>
        {
            var item = NewProduct(product);
            TakeOffReplaced(item);
            return (NamedItemViewModel)item;
        });

    /// <summary>
    /// People can have private products with the same name. Those of editors are public, and then replace the private ones.
    /// </summary>
    protected override bool IsRival(NamedItemViewModel item) =>
        item is ProductViewModel product && (!product.IsPrivate || (product.IsOwn && !CanEdit));

    private ProductViewModel NewProduct(ProductGetDto product)
    {
        var item = new ProductViewModel(_api, _session, _texts, product);
        item.PropertyChanged += (_, change) =>
        {
            if (change.PropertyName == nameof(item.Name))
                TakeOffReplaced(item);
        };
        return item;
    }

    /// <summary>
    /// The API has deleted the private products with the name of a public one.
    /// </summary>
    private void TakeOffReplaced(ProductViewModel product)
    {
        if (!product.IsPrivate)
            TakeOff(x => x is ProductViewModel { IsPrivate: true } && HasName(x, product.Name));
    }
}
