using CommunityToolkit.Mvvm.ComponentModel;
using PieceOfCake.Client.Api;
using PieceOfCake.Client.Common;
using PieceOfCake.Contracts.Common;

namespace PieceOfCake.Client.Dishes;

/// <summary>
/// One row of ingredients in the form of a dish. People find the product by typing a part of its name.
/// </summary>
/// <param name="dishId">The dish that people change, because its owner decides which private products it can have. Empty for a new one.</param>
public partial class IngredientViewModel(ApiClient api, Guid? dishId) : ObservableObject
{
    private const int MinLengthToSearch = 2;

    private readonly TypingSearch _search = new();

    [ObservableProperty]
    public partial string ProductName { get; set; } = "";

    /// <summary>
    /// Empty until people choose one, or type its whole name.
    /// </summary>
    [ObservableProperty]
    public partial IdNameDto<Guid>? Product { get; private set; }

    [ObservableProperty]
    public partial IReadOnlyList<IdNameDto<Guid>> Suggestions { get; private set; } = [];

    /// <summary>
    /// No product has exactly this name.
    /// </summary>
    [ObservableProperty]
    public partial bool IsProductUnknown { get; private set; }

    /// <summary>
    /// People asked to add a product with this name. That happens when they save the dish.
    /// </summary>
    [ObservableProperty]
    public partial bool IsProductNew { get; private set; }

    [ObservableProperty]
    public partial string? SearchError { get; private set; }

    [ObservableProperty]
    public partial float? Quantity { get; set; }

    [ObservableProperty]
    public partial Guid? MeasureUnitId { get; set; }

    /// <summary>
    /// The latest search. Ends when it is finished, or when people type on.
    /// </summary>
    public Task Search => _search.Latest;

    /// <summary>
    /// Saving skips these, so nobody has to remove a row that they added for nothing.
    /// </summary>
    public bool IsEmpty => string.IsNullOrWhiteSpace(ProductName) && Quantity is null && MeasureUnitId is null;

    public bool IsComplete => (Product is not null || IsProductNew) && Quantity is not null && MeasureUnitId is not null;

    private bool IsNamed(IdNameDto<Guid> product) =>
        product.Name.Equals(ProductName.Trim(), StringComparison.CurrentCultureIgnoreCase);

    /// <summary>
    /// Only when people ask for it, so a typo doesn't become a product.
    /// </summary>
    public void AddProduct() => (IsProductNew, IsProductUnknown) = (IsProductUnknown, false);

    public void Choose(IdNameDto<Guid> product)
    {
        _search.Cancel();
        (Product, ProductName) = (product, product.Name);
        (Suggestions, IsProductUnknown, IsProductNew, SearchError) = ([], false, false, null);
    }

    /// <summary>
    /// For when people leave the field or save: doesn't wait for a pause, and also looks up a name of one letter.
    /// </summary>
    public async Task FindProductAsync()
    {
        if (Product is null && !IsProductUnknown && !IsProductNew && !string.IsNullOrWhiteSpace(ProductName))
        {
            StartSearch(TimeSpan.Zero);
            await Search;
        }

        // Shows the name as it is in the library, for example with a capital letter.
        if (Product is not null)
            Choose(Product);
    }

    partial void OnProductNameChanged(string value)
    {
        if (Product is not null && IsNamed(Product))
            return;

        _search.Cancel();
        (Product, IsProductUnknown, IsProductNew, SearchError) = (null, false, false, null);
        if (value.Trim().Length >= MinLengthToSearch)
            StartSearch(TypingSearch.TypingPause);
        else
            Suggestions = [];
    }

    private void StartSearch(TimeSpan pause)
    {
        var url = $"api/products/search?text={Uri.EscapeDataString(ProductName.Trim())}{(dishId is null ? "" : $"&dishId={dishId}")}";
        _search.Start(pause, cancellationToken => api.GetAsync<IdNameDto<Guid>[]>(url, cancellationToken), result =>
        {
            Suggestions = result.IsSuccess ? result.Value : [];
            Product = Suggestions.FirstOrDefault(IsNamed);
            IsProductUnknown = result.IsSuccess && Product is null;
            SearchError = result.IsFailure ? result.Error.Text : null;
        });
    }
}
