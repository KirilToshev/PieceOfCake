using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Localization;
using PieceOfCake.Client.Accounts;
using PieceOfCake.Client.Api;
using PieceOfCake.Client.Common;
using PieceOfCake.Client.Texts;
using PieceOfCake.Contracts.DishFeature;

namespace PieceOfCake.Client.Dishes;

/// <summary>
/// The user's own dishes. A search also finds the public ones.
/// </summary>
public partial class DishListViewModel(ApiClient api, Session session, IStringLocalizer<AppTexts> texts) : ObservableObject
{
    private readonly TypingSearch _search = new();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Dishes), nameof(Hint))]
    private partial IReadOnlyList<DishDto> OwnDishes { get; set; } = [];

    /// <summary>
    /// What the API found, the best matches first. It returns a limited number, so some of the user's own dishes can be missing.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Dishes), nameof(Hint))]
    private partial IReadOnlyList<DishDto> FoundDishes { get; set; } = [];

    /// <summary>
    /// Only shows the dishes with this text in their name.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Dishes), nameof(Hint))]
    public partial string Search { get; set; } = "";

    /// <summary>
    /// Also searches the private dishes of others.
    /// </summary>
    [ObservableProperty]
    public partial bool IncludePrivate { get; set; }

    /// <summary>
    /// Why there is no list.
    /// </summary>
    [ObservableProperty]
    public partial string? Error { get; private set; }

    /// <summary>
    /// Why the list only has the user's own dishes.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Hint))]
    public partial string? SearchError { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Hint))]
    public partial bool IsSearching { get; private set; }

    /// <summary>
    /// The latest search. Ends when it is finished, or when people type on.
    /// </summary>
    public Task Searching => _search.Latest;

    public bool CanIncludePrivate => session.IsAdmin;

    /// <summary>
    /// The user's own dishes come first, and are there without waiting for the search.
    /// </summary>
    public IReadOnlyList<DishDto> Dishes =>
        [.. OwnDishes.Concat(FoundDishes).DistinctBy(x => x.Id).Where(x => x.Name.Contains(Search.Trim(), StringComparison.CurrentCultureIgnoreCase))];

    /// <summary>
    /// What to do when there are no dishes.
    /// </summary>
    public string? Hint =>
        Dishes.Count > 0 || IsSearching || SearchError is not null ? null
        : string.IsNullOrWhiteSpace(Search) ? texts["NoOwnDishes"]
        : texts["NoDishes"];

    [RelayCommand]
    private async Task LoadAsync(CancellationToken cancellationToken)
    {
        var result = await api.GetAsync<DishDto[]>("api/dishes", cancellationToken);
        Error = result.IsFailure ? result.Error.Text : null;
        if (result.IsSuccess)
            OwnDishes = [.. result.Value.OrderBy(x => x.Name, StringComparer.CurrentCulture)];
    }

    partial void OnSearchChanged(string value) => StartSearch(TypingSearch.TypingPause);

    partial void OnIncludePrivateChanged(bool value) => StartSearch(TimeSpan.Zero);

    private void StartSearch(TimeSpan pause)
    {
        SearchError = null;
        var text = Search.Trim();
        IsSearching = text.Length > 0;
        if (!IsSearching)
        {
            _search.Cancel();
            FoundDishes = [];
            return;
        }

        var url = $"api/dishes/search?text={Uri.EscapeDataString(text)}{(IncludePrivate ? "&includePrivate=true" : "")}";
        _search.Start(pause, cancellationToken => api.GetAsync<DishDto[]>(url, cancellationToken), result =>
        {
            FoundDishes = result.IsSuccess ? result.Value : [];
            SearchError = result.IsFailure ? result.Error.Text : null;
            IsSearching = false;
        });
    }
}
