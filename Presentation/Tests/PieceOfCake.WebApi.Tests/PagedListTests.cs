using System.Net;
using CSharpFunctionalExtensions;
using PieceOfCake.Client.Api;
using PieceOfCake.Client.Common;
using PieceOfCake.Contracts.Common;

namespace PieceOfCake.WebApi.Tests;

/// <summary>
/// The list that loads page by page, without the API. <see cref="PageTests"/> has the real pages.
/// </summary>
public class PagedListTests
{
    private readonly List<string> _urls = [];
    private readonly Queue<TaskCompletionSource<Result<PageDto<IdNameDto<Guid>>, ApiError>>> _requests = [];
    private readonly PagedList<IdNameDto<Guid>> _list;

    public PagedListTests() => _list = new(Load, x => x.Id, firstSize: 5);

    /// <summary>
    /// Waits for an answer of the test, also when it is cancelled, like an answer that is already on its way.
    /// </summary>
    private Task<Result<PageDto<IdNameDto<Guid>>, ApiError>> Load(string url, CancellationToken cancellationToken)
    {
        _urls.Add(url);
        _requests.Enqueue(new());
        return _requests.Last().Task;
    }

    private static IdNameDto<Guid> Item(string name) => new() { Id = Guid.NewGuid(), Name = name };

    private void Answer(string? next, params IdNameDto<Guid>[] items) =>
        _requests.Dequeue().SetResult(new PageDto<IdNameDto<Guid>> { Items = items, Next = next });

    private void Refuse(string text, HttpStatusCode? status = null) => _requests.Dequeue().SetResult(new ApiError(text, status));

    private void AssertShows(string names, bool hasMore, string? error = null)
    {
        Assert.Equal(names, string.Join(' ', _list.Items.Select(x => x.Name)));
        Assert.Equal((hasMore, error, false), (_list.HasMore, _list.Error, _list.IsLoading));
    }

    [Fact]
    public async Task Pages_Should_Be_Added_Until_The_Last_One()
    {
        AssertShows("", hasMore: false);
        var start = _list.StartAsync("api/dishes/page?isPrivate=true");
        Assert.True(_list.IsLoading);
        Answer("1+/=", Item("A"), Item("B"));
        await start;
        AssertShows("A B", hasMore: true);

        var more = _list.LoadMoreCommand.ExecuteAsync(null);
        // The end of the list can come into sight more than once.
        var again = _list.LoadMoreCommand.ExecuteAsync(null);
        Answer(null, Item("C"));
        await Task.WhenAll(more, again);
        AssertShows("A B C", hasMore: false);

        await _list.LoadMoreCommand.ExecuteAsync(null);
        Assert.Equal(["api/dishes/page?isPrivate=true&size=5", "api/dishes/page?isPrivate=true&size=20&after=1%2B%2F%3D"], _urls);
    }

    [Fact]
    public async Task Renamed_Item_Should_Not_Come_Twice()
    {
        var item = Item("A");
        var start = _list.StartAsync("api/products/page");
        Answer("1", item, Item("B"));
        await start;

        var more = _list.LoadMoreCommand.ExecuteAsync(null);
        Answer(null, Item("C"), item with { Name = "D" });
        await more;

        AssertShows("A B C", hasMore: false);
        Assert.Equal("api/products/page?size=5", _urls[0]);
    }

    [Fact]
    public async Task Items_Should_Be_Added_And_Removed_Without_Losing_The_Place()
    {
        var start = _list.StartAsync("list");
        Assert.False(_list.IsCurrent);
        Answer("1", Item("A"), Item("B"));
        await start;
        Assert.True(_list.IsCurrent);

        var added = Item("Z");
        _list.AddFirst(added);
        _list.Remove(x => x.Name == "A");
        AssertShows("Z B", hasMore: true);
        _list.AddFirst(added with { Name = "Y" });
        AssertShows("Y B", hasMore: true);

        // The added one is also in its own place on a later page.
        var more = _list.LoadMoreCommand.ExecuteAsync(null);
        Assert.True(_list.IsCurrent);
        Answer("2", Item("C"), added);
        await more;
        AssertShows("Y B C", hasMore: true);

        var failing = _list.LoadMoreCommand.ExecuteAsync(null);
        Refuse("Failed.");
        await failing;
        Assert.True(_list.IsCurrent);
        var other = _list.StartAsync("other");
        Refuse("Failed.");
        await other;
        Assert.False(_list.IsCurrent);
    }

    [Fact]
    public async Task Failed_Page_Should_Be_Tried_Again_From_The_Same_Place()
    {
        var start = _list.StartAsync("list");
        Refuse("No connection.");
        await start;
        AssertShows("", hasMore: true, "No connection.");

        var retry = _list.LoadMoreCommand.ExecuteAsync(null);
        Assert.Null(_list.Error);
        Answer("1", Item("A"));
        await retry;
        AssertShows("A", hasMore: true);

        foreach (var status in new HttpStatusCode?[] { null, HttpStatusCode.InternalServerError, HttpStatusCode.Unauthorized })
        {
            var failing = _list.LoadMoreCommand.ExecuteAsync(null);
            Refuse("Failed.", status);
            await failing;
            AssertShows("A", hasMore: true, "Failed.");
        }

        var last = _list.LoadMoreCommand.ExecuteAsync(null);
        Answer(null, Item("B"));
        await last;
        AssertShows("A B", hasMore: false);
        Assert.Equal(["list?size=5", "list?size=5", .. Enumerable.Repeat("list?size=20&after=1", 4)], _urls);
    }

    [Fact]
    public async Task Refused_Position_Should_Load_The_List_From_The_Start()
    {
        var start = _list.StartAsync("list");
        Answer("old", Item("A"), Item("B"));
        await start;

        var more = _list.LoadMoreCommand.ExecuteAsync(null);
        Refuse("The list can't continue from here.", HttpStatusCode.BadRequest);
        while (_requests.Count == 0)
            await Task.Yield();
        Answer("new", Item("B"), Item("C"));
        await more;

        AssertShows("B C", hasMore: true);
        Assert.Equal(["list?size=5", "list?size=20&after=old", "list?size=5"], _urls);
    }

    [Fact]
    public async Task Refused_First_Page_Should_Not_Be_Tried_Again_By_Itself()
    {
        var start = _list.StartAsync("list");
        Refuse("Wrong.", HttpStatusCode.BadRequest);
        await start;

        AssertShows("", hasMore: true, "Wrong.");
        Assert.Single(_urls);
    }

    [Fact]
    public async Task New_List_Should_Replace_The_Old_One_And_Ignore_Its_Late_Answers()
    {
        var first = _list.StartAsync("old");
        Answer("1", Item("A"));
        await first;

        var more = _list.LoadMoreCommand.ExecuteAsync(null);
        var start = _list.StartAsync("new");
        // The old items stay until the new ones are there.
        Assert.Equal(("A", true), (_list.Items.Single().Name, _list.IsLoading));
        Answer("2", Item("B"));
        await more;
        Assert.Equal(("A", true), (_list.Items.Single().Name, _list.IsLoading));
        Answer(null, Item("C"));
        await start;
        AssertShows("C", hasMore: false);

        var failing = _list.StartAsync("new");
        Refuse("No connection.");
        await failing;
        // These items would be the answer to another question.
        AssertShows("", hasMore: true, "No connection.");
    }

    [Fact]
    public async Task Only_The_Last_Typed_Search_Should_Be_Sent()
    {
        var typed = new[] { "s", "so", "soup" }.Select(x => _list.StartAsync($"list?text={x}", TimeSpan.FromMilliseconds(50))).ToList();
        while (_requests.Count == 0)
            await Task.Delay(10);
        Answer(null, Item("Soup"));
        await Task.WhenAll(typed);

        AssertShows("Soup", hasMore: false);
        Assert.Equal(["list?text=soup&size=5"], _urls);
    }
}
