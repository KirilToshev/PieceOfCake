using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Localization;
using PieceOfCake.Client.Accounts;
using PieceOfCake.Client.Api;
using PieceOfCake.Client.Texts;
using PieceOfCake.Contracts.Common;

namespace PieceOfCake.Client.NamedItems;

/// <summary>
/// Everything of one kind that only has a name, such as the products. People search and add with the same text,
/// so they see what is already there before they add it again.
/// </summary>
/// <param name="url">The address of the list in the API.</param>
public abstract partial class NamedItemListViewModel(
    ApiClient api, Session session, IStringLocalizer<AppTexts> texts, string url) : ObservableObject
{
    private readonly List<NamedItemViewModel> _allItems = [];

    /// <summary>
    /// Only shows the items with this text in their name.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NewName))]
    public partial string Search { get; set; } = "";

    /// <summary>
    /// An item with a new name keeps its place until the next search. Otherwise it would disappear
    /// for people who searched for a typo and corrected it.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NewName))]
    public partial IReadOnlyList<NamedItemViewModel> Items { get; private set; } = [];

    /// <summary>
    /// Why there is no list.
    /// </summary>
    [ObservableProperty]
    public partial string? Error { get; private set; }

    [ObservableProperty]
    public partial string? AddError { get; private set; }

    /// <summary>
    /// What was just added or deleted.
    /// </summary>
    [ObservableProperty]
    public partial string? Status { get; private set; }

    /// <summary>
    /// What people can add now. Empty when they typed nothing, or a name that is already there.
    /// </summary>
    public string? NewName => Search.Trim() is { Length: > 0 } name
        && !_allItems.Any(x => x.Name.Equals(name, StringComparison.CurrentCultureIgnoreCase)) ? name : null;

    /// <summary>
    /// Whether the user may change and delete the items.
    /// </summary>
    public bool CanEdit => session.User is { CanEdit: true };

    [RelayCommand]
    private async Task LoadAsync(CancellationToken cancellationToken)
    {
        var result = await api.GetAsync<IdNameDto<Guid>[]>(url, cancellationToken);
        Error = result.IsFailure ? result.Error.Text : null;
        if (result.IsFailure)
            return;

        _allItems.Clear();
        _allItems.AddRange(result.Value.Select(NewItem));
        ShowItems();
    }

    [RelayCommand]
    private async Task AddAsync()
    {
        if (NewName is not { } name)
            return;

        (AddError, Status) = (null, null);
        var result = await api.PostAsync<IdNameDto<Guid>>(url, new { name });
        if (result.IsFailure)
        {
            AddError = result.Error.Text;
            return;
        }

        _allItems.Add(NewItem(result.Value));
        ShowItems();
        Status = texts["Added", result.Value.Name];
    }

    /// <summary>
    /// Takes an item off the list, once it is deleted.
    /// </summary>
    [RelayCommand]
    private void Remove(NamedItemViewModel item)
    {
        _allItems.Remove(item);
        ShowItems();
        (AddError, Status) = (null, texts["Deleted", item.Name]);
    }

    partial void OnSearchChanged(string value)
    {
        (AddError, Status) = (null, null);
        ShowItems();
    }

    private void ShowItems() => Items = [.. _allItems
        .Where(x => x.Name.Contains(Search.Trim(), StringComparison.CurrentCultureIgnoreCase))
        .OrderBy(x => x.Name, StringComparer.CurrentCulture)];

    private NamedItemViewModel NewItem(IdNameDto<Guid> item) => new(api, texts, $"{url}/{item.Id}", item);
}
