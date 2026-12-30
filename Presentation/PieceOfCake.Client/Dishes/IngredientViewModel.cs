using CommunityToolkit.Mvvm.ComponentModel;
using PieceOfCake.Client.Api;
using PieceOfCake.Client.Common;
using PieceOfCake.Contracts.IngredientFeature;

namespace PieceOfCake.Client.Dishes;

/// <summary>
/// One row of ingredients in the form of a dish. People find the product by typing a part of its name.
/// </summary>
public partial class IngredientViewModel(ApiClient api) : ObservableObject
{
    private const int MinLengthToSearch = 2;

    private readonly TypingSearch _search = new();

    [ObservableProperty]
    public partial string ProductName { get; set; } = "";

    /// <summary>
    /// Empty until people choose one, or type its whole name.
    /// </summary>
    [ObservableProperty]
    public partial ProductGetDto? Product { get; private set; }

    [ObservableProperty]
    public partial IReadOnlyList<ProductGetDto> Suggestions { get; private set; } = [];

    /// <summary>
    /// No product has exactly this name.
    /// </summary>
    [ObservableProperty]
    public partial bool IsProductUnknown { get; private set; }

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

    public bool IsComplete => Product is not null && Quantity is not null && MeasureUnitId is not null;

    public bool IsNamed(ProductGetDto product) =>
        product.Name.Equals(ProductName.Trim(), StringComparison.CurrentCultureIgnoreCase);

    public void Choose(ProductGetDto product)
    {
        _search.Cancel();
        (Product, ProductName) = (product, product.Name);
        (Suggestions, IsProductUnknown, SearchError) = ([], false, null);
    }

    /// <summary>
    /// For when people leave the field or save: doesn't wait for a pause, and also looks up a name of one letter.
    /// </summary>
    public async Task FindProductAsync()
    {
        if (Product is null && !IsProductUnknown && !string.IsNullOrWhiteSpace(ProductName))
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
        (Product, IsProductUnknown, SearchError) = (null, false, null);
        if (value.Trim().Length >= MinLengthToSearch)
            StartSearch(TypingSearch.TypingPause);
        else
            Suggestions = [];
    }

    private void StartSearch(TimeSpan pause)
    {
        var url = $"api/products/search?text={Uri.EscapeDataString(ProductName.Trim())}";
        _search.Start(pause, cancellationToken => api.GetAsync<ProductGetDto[]>(url, cancellationToken), result =>
        {
            Suggestions = result.IsSuccess ? result.Value : [];
            Product = Suggestions.FirstOrDefault(IsNamed);
            IsProductUnknown = result.IsSuccess && Product is null;
            SearchError = result.IsFailure ? result.Error.Text : null;
        });
    }
}
