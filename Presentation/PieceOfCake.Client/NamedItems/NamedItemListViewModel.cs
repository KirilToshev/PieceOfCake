using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CSharpFunctionalExtensions;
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
/// <param name="hasOrder">People decide the order. Otherwise the items are sorted by name.</param>
public abstract partial class NamedItemListViewModel(
    ApiClient api, Session session, IStringLocalizer<AppTexts> texts, string url, bool hasOrder = false) : ObservableObject
{
    private readonly List<NamedItemViewModel> _allItems = [];

    /// <summary>
    /// Only shows the items with this text in their name.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NewName), nameof(CanMove))]
    public partial string Search { get; set; } = "";

    /// <summary>
    /// An item with a new name keeps its place until the next search. Otherwise it would disappear
    /// for people who searched for a typo and corrected it.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NewName), nameof(Groups))]
    public partial IReadOnlyList<NamedItemViewModel> Items { get; private set; } = [];

    /// <summary>
    /// The items in the sections of the page. Most lists have only one.
    /// </summary>
    public virtual IReadOnlyList<NamedItemGroup> Groups => Items.Count > 0 ? [new(Title: null, Help: null, Items)] : [];

    /// <summary>
    /// Why there is no list.
    /// </summary>
    [ObservableProperty]
    public partial string? Error { get; private set; }

    /// <summary>
    /// Why the item wasn't added or moved.
    /// </summary>
    [ObservableProperty]
    public partial string? ActionError { get; private set; }

    /// <summary>
    /// What was just added, moved or deleted.
    /// </summary>
    [ObservableProperty]
    public partial string? Status { get; private set; }

    /// <summary>
    /// What people can add now. Empty when they typed nothing, or a name that is already there.
    /// </summary>
    public string? NewName => Search.Trim() is { Length: > 0 } name
        && !_allItems.Any(x => HasName(x, name) && IsRival(x)) ? name : null;

    /// <summary>
    /// Whether the user has the claim to change what everyone shares.
    /// </summary>
    public bool CanEdit => session.User is { CanEdit: true };

    /// <summary>
    /// Whether the user may move the items up and down. Not during a search, because it can hide the ones in between.
    /// </summary>
    public bool CanMove => hasOrder && CanEdit && string.IsNullOrWhiteSpace(Search);

    /// <summary>
    /// One at a time, because each move starts from the order after the previous one.
    /// </summary>
    public bool IsMoving => MoveUpCommand.IsRunning || MoveDownCommand.IsRunning;

    [RelayCommand]
    private async Task LoadAsync(CancellationToken cancellationToken)
    {
        var result = await GetItemsAsync(cancellationToken);
        Error = result.IsFailure ? result.Error.Text : null;
        if (result.IsFailure)
            return;

        _allItems.Clear();
        _allItems.AddRange(result.Value);
        ShowItems();
    }

    protected virtual async Task<Result<IReadOnlyList<NamedItemViewModel>, ApiError>> GetItemsAsync(CancellationToken cancellationToken) =>
        await api.GetAsync<IdNameDto<Guid>[]>(url, cancellationToken).Map(items => (IReadOnlyList<NamedItemViewModel>)[.. items.Select(NewItem)]);

    protected virtual Task<Result<NamedItemViewModel, ApiError>> AddItemAsync(string name) =>
        api.PostAsync<IdNameDto<Guid>>(url, new { name }).Map(NewItem);

    /// <summary>
    /// Whether nobody can add another item with the name of this one.
    /// </summary>
    protected virtual bool IsRival(NamedItemViewModel item) => true;

    protected static bool HasName(NamedItemViewModel item, string name) => item.Name.Equals(name, StringComparison.CurrentCultureIgnoreCase);

    [RelayCommand]
    private async Task AddAsync()
    {
        if (NewName is not { } name)
            return;

        (ActionError, Status) = (null, null);
        var result = await AddItemAsync(name);
        if (result.IsFailure)
        {
            ActionError = result.Error.Text;
            return;
        }

        _allItems.Add(result.Value);
        ShowItems();
        Status = texts["Added", result.Value.Name];
    }

    [RelayCommand]
    private Task MoveUpAsync(NamedItemViewModel item) => MoveAsync(item, -1);

    [RelayCommand]
    private Task MoveDownAsync(NamedItemViewModel item) => MoveAsync(item, 1);

    private async Task MoveAsync(NamedItemViewModel item, int step)
    {
        (ActionError, Status) = (null, null);
        // The first position is 1, and the first index is 0.
        var position = _allItems.IndexOf(item) + 1 + step;
        var result = await api.PutAsync<IdNameDto<Guid>[]>($"{url}/{item.Id}/position", new { position });
        if (result.IsFailure)
        {
            ActionError = item.Explain(result.Error);
            return;
        }

        // The API returns the whole list, so this also shows what others changed in the meantime.
        var items = result.Value.Select(x => _allItems.Find(old => old.Id == x.Id) ?? NewItem(x)).ToList();
        _allItems.Clear();
        _allItems.AddRange(items);
        ShowItems();
        Status = texts["Moved", item.Name, items.IndexOf(item) + 1, items.Count];
    }

    /// <summary>
    /// Takes an item off the list, once it is deleted.
    /// </summary>
    [RelayCommand]
    private void Remove(NamedItemViewModel item)
    {
        _allItems.Remove(item);
        ShowItems();
        (ActionError, Status) = (null, texts["Deleted", item.Name]);
    }

    /// <summary>
    /// For items that are gone. The others keep their place.
    /// </summary>
    protected void TakeOff(Func<NamedItemViewModel, bool> isGone)
    {
        _allItems.RemoveAll(x => isGone(x));
        Items = [.. Items.Where(x => !isGone(x))];
    }

    partial void OnSearchChanged(string value)
    {
        (ActionError, Status) = (null, null);
        ShowItems();
    }

    private void ShowItems()
    {
        var found = _allItems.Where(x => x.Name.Contains(Search.Trim(), StringComparison.CurrentCultureIgnoreCase));
        Items = [.. hasOrder ? found : found.OrderBy(x => x.Name, StringComparer.CurrentCulture)];
    }

    private NamedItemViewModel NewItem(IdNameDto<Guid> item) => new(api, texts, $"{url}/{item.Id}", item, CanEdit);
}
