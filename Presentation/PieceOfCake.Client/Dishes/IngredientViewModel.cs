using CommunityToolkit.Mvvm.ComponentModel;
using PieceOfCake.Contracts.IngredientFeature;

namespace PieceOfCake.Client.Dishes;

/// <summary>
/// One row of ingredients in the form of a dish.
/// </summary>
/// <param name="products">All products. The form adds new ones to it.</param>
public partial class IngredientViewModel(IReadOnlyCollection<ProductGetDto> products) : ObservableObject
{
    /// <summary>
    /// People type the name, because the list of products is long.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Product), nameof(IsProductUnknown))]
    public partial string ProductName { get; set; } = "";

    [ObservableProperty]
    public partial float? Quantity { get; set; }

    [ObservableProperty]
    public partial Guid? MeasureUnitId { get; set; }

    public ProductGetDto? Product =>
        products.FirstOrDefault(x => x.Name.Equals(ProductName.Trim(), StringComparison.CurrentCultureIgnoreCase));

    public bool IsProductUnknown => !string.IsNullOrWhiteSpace(ProductName) && Product is null;

    /// <summary>
    /// Saving skips these, so nobody has to remove a row that they added for nothing.
    /// </summary>
    public bool IsEmpty => string.IsNullOrWhiteSpace(ProductName) && Quantity is null && MeasureUnitId is null;

    public bool IsComplete => Product is not null && Quantity is not null && MeasureUnitId is not null;

    /// <summary>
    /// Looks the product up again, after the list changed.
    /// </summary>
    public void RefreshProduct()
    {
        OnPropertyChanged(nameof(Product));
        OnPropertyChanged(nameof(IsProductUnknown));
    }
}
