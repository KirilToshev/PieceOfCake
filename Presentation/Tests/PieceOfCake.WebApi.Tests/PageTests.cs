using System.Net;
using System.Net.Http.Headers;
using Microsoft.AspNetCore.Mvc;
using PieceOfCake.Contracts.Common;
using PieceOfCake.Contracts.DishFeature;
using PieceOfCake.Contracts.IngredientFeature;
using PieceOfCake.DAL.Identity;

namespace PieceOfCake.WebApi.Tests;

/// <summary>
/// The lists that are loaded page by page. All tests share a database, so they search for names that only they use.
/// </summary>
[Collection(ApiCollection.Name)]
public class PageTests(ApiFixture api) : IAsyncLifetime
{
    private readonly string _part = $"{Guid.NewGuid():N}"[..12];
    private readonly HttpClient _owner = api.CreateClient();
    private readonly HttpClient _someoneElse = api.CreateSignedInClient(ApiFixture.NoClaims);
    private readonly HttpClient _reviewer = api.CreateSignedInClient(Claims.CanReview);
    private readonly HttpClient _editor = api.CreateSignedInClient(Claims.CanEdit);
    private readonly HttpClient _admin = api.CreateSignedInClient(Roles.Admin);

    public async Task InitializeAsync () => _owner.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
        "Bearer", (await api.RegisterAndLogin($"{Guid.NewGuid():N}@example.com")).AccessToken);

    public Task DisposeAsync () => Task.CompletedTask;

    private static async Task<T> Read<T> (HttpResponseMessage response, HttpStatusCode expected = HttpStatusCode.OK)
    {
        Assert.True(expected == response.StatusCode, $"{response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }

    private async Task AddProducts (HttpClient client, params string[] names)
    {
        foreach (var name in names)
            await Read<ProductGetDto>(await client.PostAsJsonAsync("/api/products", new { name = $"{name} {_part}" }), HttpStatusCode.Created);
    }

    private async Task<DishDto> AddDish (HttpClient client, string name) =>
        await Read<DishDto>(await client.PostAsJsonAsync("/api/dishes", await api.NewDish($"{name} {_part}")), HttpStatusCode.Created);

    /// <summary>
    /// The names on each page, without the part that all names of a test share.
    /// </summary>
    private async Task<List<string[]>> GetPages<T> (HttpClient client, string url) where T : IdNameDto<Guid>
    {
        var pages = new List<string[]>();
        string? next = null;
        do
        {
            var page = (await client.GetFromJsonAsync<PageDto<T>>(next is null ? url : $"{url}&after={next}"))!;
            pages.Add([.. page.Items.Select(x => x.Name.Replace($" {_part}", ""))]);
            next = page.Next;
        } while (next is not null);
        return pages;
    }

    [Fact]
    public async Task Private_Products_Should_Only_Be_Listed_For_Who_Can_See_Them ()
    {
        await AddProducts(_owner, "D", "B", "Таратор");
        await AddProducts(_someoneElse, "A");
        await AddProducts(_editor, "C", "E");
        var url = $"/api/products/page?text={_part}&size=2";

        foreach (var client in new[] { _owner, _someoneElse, _reviewer, _editor, _admin })
            Assert.Equal([["C", "E"]], await GetPages<ProductGetDto>(client, url));

        url += "&isPrivate=true";
        Assert.Equal([["B", "D"], ["Таратор"]], await GetPages<ProductGetDto>(_owner, url));
        Assert.Equal([["A"]], await GetPages<ProductGetDto>(_someoneElse, url));
        foreach (var client in new[] { _reviewer, _editor, _admin })
            Assert.Equal([["A", "B"], ["D", "Таратор"]], await GetPages<ProductGetDto>(client, url));
    }

    [Fact]
    public async Task Own_Private_Products_Should_Come_First ()
    {
        await AddProducts(_someoneElse, "A");
        var reviewer = api.CreateClient();
        reviewer.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", (await api.RegisterAndLogin($"{Guid.NewGuid():N}@example.com", Claims.CanReview)).AccessToken);
        await AddProducts(reviewer, "Z");

        Assert.Equal([["Z"], ["A"]], await GetPages<ProductGetDto>(reviewer, $"/api/products/page?text={_part}&isPrivate=true&size=1"));
    }

    [Fact]
    public async Task Private_Dishes_Of_Others_Should_Only_Be_Found_By_Administrators_Who_Ask ()
    {
        await AddDish(_owner, "B");
        await AddDish(_admin, "C");
        var approved = await AddDish(_owner, "A");
        var asked = await Read<DishDto>(await _owner.PostAsync($"/api/dishes/{approved.Id}/approval-request", null));
        Assert.Equal(
            HttpStatusCode.NoContent,
            (await _admin.PostAsJsonAsync($"/api/dishes/{approved.Id}/approve", new DishApproveDto(asked.Review!.RequestedAt))).StatusCode);
        var url = $"/api/dishes/page?text={_part}&size=1";

        // An approved dish is public, also for its owner.
        foreach (var client in new[] { _owner, _someoneElse, _reviewer, _editor, _admin })
        {
            Assert.Equal([["A"]], await GetPages<DishDto>(client, url));
            // Administrators and editors can change it, but it isn't theirs.
            Assert.Equal(client == _owner, (await client.GetFromJsonAsync<PageDto<DishDto>>(url))!.Items.Single().IsOwn);
        }

        url += "&isPrivate=true";
        Assert.Equal([["B"]], await GetPages<DishDto>(_owner, url));
        foreach (var client in new[] { _someoneElse, _reviewer, _editor })
            Assert.Equal([[]], await GetPages<DishDto>(client, url));
        Assert.Equal([["C"]], await GetPages<DishDto>(_admin, url));

        url += "&includePrivate=true";
        Assert.Equal([["C"], ["B"]], await GetPages<DishDto>(_admin, url));
        foreach (var client in new[] { _owner, _someoneElse, _reviewer, _editor })
            Assert.Contains("Only an administrator", (await Read<ProblemDetails>(await client.GetAsync(url), HttpStatusCode.Forbidden)).Detail);

        var found = (await _admin.GetFromJsonAsync<PageDto<DishDto>>(url.Replace("size=1", "size=2")))!.Items;
        Assert.Equal([true, false], found.Select(x => x.IsOwn));

        // Without a search, administrators only get their own.
        var all = await GetPages<DishDto>(_admin, "/api/dishes/page?size=50&isPrivate=true&includePrivate=true");
        Assert.Contains("C", all.SelectMany(x => x));
        Assert.DoesNotContain("B", all.SelectMany(x => x));
    }

    [Fact]
    public async Task Pages_Should_Have_The_Whole_List ()
    {
        var all = (await _owner.GetFromJsonAsync<MeasureUnitGetDto[]>("/api/measure-units"))!.Select(x => x.Name).ToList();

        var pages = await GetPages<MeasureUnitGetDto>(_owner, "/api/measure-units/page?size=3");

        Assert.Equal(all.Order(), pages.SelectMany(x => x).Order());
        Assert.Equal((all.Count + 2) / 3, pages.Count);
        Assert.Contains("Lentil soup", (await GetPages<DishDto>(_owner, "/api/dishes/page?")).SelectMany(x => x));
        // The starting dishes have no owner.
        Assert.False((await _admin.GetFromJsonAsync<DishDto>($"/api/dishes/{await api.FindStartingDish()}"))!.IsOwn);
    }

    [Theory]
    [InlineData("/api/dishes/page")]
    [InlineData("/api/products/page")]
    [InlineData("/api/measure-units/page")]
    public async Task Wrong_Size_Or_Position_Should_Be_Refused (string url)
    {
        foreach (var size in new[] { "0", "-1", "51" })
            Assert.Equal("A page can have 1 to 50 items.", await GetError($"{url}?size={size}"));
        foreach (var after in new[] { "abc", "%3F", "MHxub3QtYW4taWR8UmljZQ" })
            Assert.Equal("The list can't continue from here. Load it again from the start.", await GetError($"{url}?after={after}"));
        await GetError($"{url}?size=many");
    }

    private async Task<string?> GetError (string url) =>
        (await Read<ProblemDetails>(await _owner.GetAsync(url), HttpStatusCode.BadRequest)).Detail;
}
