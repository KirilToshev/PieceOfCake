using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CSharpFunctionalExtensions;
using Microsoft.Extensions.Localization;
using PieceOfCake.Client.Accounts;
using PieceOfCake.Client.Api;
using PieceOfCake.Client.Common;
using PieceOfCake.Client.Texts;
using PieceOfCake.Contracts.Common;
using PieceOfCake.Contracts.IngredientFeature;

namespace PieceOfCake.Client.NamedItems;

/// <summary>
/// The products in two lists. The private ones come first, because the public ones are a long list.
/// People search and add with the same text, so they see what is already there before they add it again.
/// </summary>
public partial class ProductListViewModel : ObservableObject
{
    internal const string Url = "api/products";

    /// <summary>
    /// Few, so the public products are in sight too.
    /// </summary>
    private const int FirstPrivateProducts = 5;

    private readonly ApiClient _api;
    private readonly Session _session;
    private readonly IStringLocalizer<AppTexts> _texts;

    public ProductListViewModel(ApiClient api, Session session, IStringLocalizer<AppTexts> texts)
    {
        (_api, _session, _texts) = (api, session, texts);
        PrivateProducts = new(GetPageAsync, x => x.Id, FirstPrivateProducts);
        PublicProducts = new(GetPageAsync, x => x.Id);
        PrivateProducts.PropertyChanged += (_, _) => OnPropertyChanged(nameof(NewName));
        PublicProducts.PropertyChanged += (_, _) => OnPropertyChanged(nameof(NewName));
    }

    /// <summary>
    /// The user's own ones first. Who looks after the library also sees those of others.
    /// </summary>
    public PagedList<ProductViewModel> PrivateProducts { get; }

    public PagedList<ProductViewModel> PublicProducts { get; }

    /// <summary>
    /// Only shows the products with this text in their name, in both lists.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NewName))]
    public partial string Search { get; set; } = "";

    /// <summary>
    /// Why there are no lists. After a search, each list has its own error.
    /// </summary>
    [ObservableProperty]
    public partial string? Error { get; private set; }

    /// <summary>
    /// Why the product wasn't added.
    /// </summary>
    [ObservableProperty]
    public partial string? ActionError { get; private set; }

    /// <summary>
    /// What was just added or deleted.
    /// </summary>
    [ObservableProperty]
    public partial string? Status { get; private set; }

    /// <summary>
    /// The latest search. Ends when both lists are there, or when people type on.
    /// </summary>
    public Task Searching => Task.WhenAll(PrivateProducts.Loading, PublicProducts.Loading);

    /// <summary>
    /// What people can add now. Empty when they typed nothing or a name that is already there, and until the search is finished.
    /// The best matches come first, so the same name is always on the first page.
    /// </summary>
    public string? NewName => Search.Trim() is { Length: > 0 } name
        && PrivateProducts.IsCurrent && PublicProducts.IsCurrent
        && !PrivateProducts.Items.Concat(PublicProducts.Items).Any(x => HasName(x, name) && IsRival(x)) ? name : null;

    private bool CanEdit => _session.User is { CanEdit: true };

    [RelayCommand]
    private async Task LoadAsync()
    {
        Error = null;
        StartSearch(pause: default);
        await Searching;
        Error = PrivateProducts.Error ?? PublicProducts.Error;
    }

    /// <summary>
    /// Adds a private product. Those of editors are public.
    /// </summary>
    [RelayCommand]
    private async Task AddAsync()
    {
        if (NewName is not { } name)
            return;

        (ActionError, Status) = (null, null);
        var result = await _api.PostAsync<ProductGetDto>(Url, new ProductCreateDto { Name = name });
        if (result.IsFailure)
        {
            ActionError = result.Error.Text;
            return;
        }

        var product = NewProduct(result.Value);
        TakeOffReplaced(product);
        // People can search for something else by now.
        if (Search.Trim() == name)
            (product.IsPrivate ? PrivateProducts : PublicProducts).AddFirst(product);
        Status = _texts["Added", product.Name];
    }

    /// <summary>
    /// Takes a product off the list, once it is deleted.
    /// </summary>
    [RelayCommand]
    private void Remove(ProductViewModel product)
    {
        (product.IsPrivate ? PrivateProducts : PublicProducts).Remove(x => x.Id == product.Id);
        (ActionError, Status) = (null, _texts["Deleted", product.Name]);
    }

    partial void OnSearchChanged(string value)
    {
        (ActionError, Status) = (null, null);
        StartSearch(TypingSearch.TypingPause);
    }

    private void StartSearch(TimeSpan pause)
    {
        var text = Search.Trim();
        var query = text.Length > 0 ? $"&text={Uri.EscapeDataString(text)}" : "";
        // Nobody waits for these here, but for Searching.
        _ = PrivateProducts.StartAsync($"{Url}/page?isPrivate=true{query}", pause);
        _ = PublicProducts.StartAsync($"{Url}/page?isPrivate=false{query}", pause);
    }

    private Task<Result<PageDto<ProductViewModel>, ApiError>> GetPageAsync(string url, CancellationToken cancellationToken) =>
        _api.GetAsync<PageDto<ProductGetDto>>(url, cancellationToken).Map(page =>
            new PageDto<ProductViewModel> { Items = [.. page.Items.Select(NewProduct)], Next = page.Next });

    /// <summary>
    /// Whether nobody can add another product with the name of this one. People can have private products with the same name.
    /// Those of editors are public, and then replace the private ones.
    /// </summary>
    private bool IsRival(ProductViewModel product) => !product.IsPrivate || (product.IsOwn && !CanEdit);

    private static bool HasName(ProductViewModel product, string name) => product.Name.Equals(name, StringComparison.CurrentCultureIgnoreCase);

    private ProductViewModel NewProduct(ProductGetDto dto)
    {
        var product = new ProductViewModel(_api, _session, _texts, dto);
        product.PropertyChanged += (_, change) =>
        {
            if (change.PropertyName == nameof(product.Name))
                TakeOffReplaced(product);
        };
        return product;
    }

    /// <summary>
    /// The API has deleted the private products with the name of a public one.
    /// </summary>
    private void TakeOffReplaced(ProductViewModel product)
    {
        if (!product.IsPrivate)
            PrivateProducts.Remove(x => HasName(x, product.Name));
    }
}
