using System.Net;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CSharpFunctionalExtensions;
using PieceOfCake.Client.Api;
using PieceOfCake.Contracts.Common;

namespace PieceOfCake.Client.Common;

/// <summary>
/// A list that loads page by page, when people scroll to its end or ask for more.
/// </summary>
/// <param name="load">Gets one page from this address. Usually <see cref="ApiClient.GetAsync"/>.</param>
/// <param name="getId">An item that got another name between two pages can come again. The list shows it only once.</param>
/// <param name="firstSize">How many items the first page has. The next ones always have <see cref="PageSize"/>.</param>
public partial class PagedList<TItem>(
    Func<string, CancellationToken, Task<Result<PageDto<TItem>, ApiError>>> load,
    Func<TItem, Guid> getId,
    int firstSize = PagedList<TItem>.PageSize) : ObservableObject
{
    public const int PageSize = 20;

    private readonly TypingSearch _search = new();
    private string _url = "";

    /// <summary>
    /// Where the next page starts. Empty when that is the first one.
    /// </summary>
    private string? _next;

    /// <summary>
    /// A new list only replaces the old one when it arrives, so the page doesn't flicker while people type.
    /// </summary>
    [ObservableProperty]
    public partial IReadOnlyList<TItem> Items { get; private set; } = [];

    /// <summary>
    /// Whether there is a page that isn't loaded yet. Also after an error, to try again.
    /// </summary>
    [ObservableProperty]
    public partial bool HasMore { get; private set; }

    [ObservableProperty]
    public partial bool IsLoading { get; private set; }

    /// <summary>
    /// Whether the items belong to the latest list. Not while its first page still loads, or when that failed.
    /// </summary>
    [ObservableProperty]
    public partial bool IsCurrent { get; private set; }

    /// <summary>
    /// Why the last page didn't load. Then only people themselves should ask for it again,
    /// because the end of the list stays in sight, and scrolling would try it over and over.
    /// </summary>
    [ObservableProperty]
    public partial string? Error { get; private set; }

    /// <summary>
    /// The page that loads now. Ends when it is there, or when another list starts.
    /// </summary>
    public Task Loading => _search.Latest;

    /// <summary>
    /// Shows another list, for example for a new search. A page that still loads is for the old one, so it is cancelled.
    /// </summary>
    /// <param name="url">The address in the API, with everything except the size and the position.</param>
    /// <param name="pause">How long to wait first, for people who are still typing.</param>
    public Task StartAsync(string url, TimeSpan pause = default)
    {
        (_url, _next, IsCurrent) = (url, null, false);
        return LoadPageAsync(pause);
    }

    /// <summary>
    /// Loads the next page, or tries the one again that failed.
    /// </summary>
    [RelayCommand]
    private Task LoadMoreAsync() => HasMore && !IsLoading ? LoadPageAsync(pause: default) : Loading;

    /// <summary>
    /// For an item that was just added. It comes first, so people see it, and goes to its own place in the next list.
    /// </summary>
    public void AddFirst(TItem item) => Items = [item, .. Items.Where(x => getId(x) != getId(item))];

    /// <summary>
    /// For items that are gone. The next page still starts at the right place.
    /// </summary>
    public void Remove(Func<TItem, bool> isGone) => Items = [.. Items.Where(x => !isGone(x))];

    private Task LoadPageAsync(TimeSpan pause)
    {
        (IsLoading, Error) = (true, null);
        _search.Start(pause, GetPageAsync, Show);
        return Loading;
    }

    private async Task<(Result<PageDto<TItem>, ApiError> Page, bool IsFirst)> GetPageAsync(CancellationToken cancellationToken)
    {
        if (_next is { } next)
        {
            var page = await load(GetUrl(PageSize, next), cancellationToken);
            // The rest of the address has worked before, so the API no longer knows the position. For example, after an update.
            if (page.IsSuccess || page.Error.Status != HttpStatusCode.BadRequest)
                return (page, IsFirst: false);
        }

        return (await load(GetUrl(firstSize, next: null), cancellationToken), IsFirst: true);
    }

    private string GetUrl(int size, string? next) =>
        $"{_url}{(_url.Contains('?') ? '&' : '?')}size={size}{(next is null ? "" : $"&after={Uri.EscapeDataString(next)}")}";

    private void Show((Result<PageDto<TItem>, ApiError> Page, bool IsFirst) answer)
    {
        var (page, isFirst) = answer;
        if (isFirst)
            (Items, _next, IsCurrent) = ([], null, page.IsSuccess);

        if (page.IsSuccess)
        {
            var known = Items.Select(getId).ToHashSet();
            Items = [.. Items, .. page.Value.Items.Where(x => known.Add(getId(x)))];
            _next = page.Value.Next;
        }

        Error = page.IsFailure ? page.Error.Text : null;
        HasMore = page.IsFailure || _next is not null;
        IsLoading = false;
    }
}
