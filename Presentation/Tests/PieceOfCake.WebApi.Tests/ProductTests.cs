using System.Net;
using System.Net.Http.Headers;
using Microsoft.AspNetCore.Mvc;
using PieceOfCake.Contracts.AccountFeature;
using PieceOfCake.Contracts.Common;
using PieceOfCake.Contracts.DishFeature;
using PieceOfCake.Contracts.IngredientFeature;
using PieceOfCake.DAL.Identity;

namespace PieceOfCake.WebApi.Tests;

/// <summary>
/// Who can see and change private and public products.
/// </summary>
[Collection(ApiCollection.Name)]
public class ProductTests(ApiFixture api) : IAsyncLifetime
{
    private readonly string _ownerEmail = $"{Guid.NewGuid():N}@example.com";
    private readonly HttpClient _owner = api.CreateClient();
    private readonly HttpClient _someoneElse = api.CreateSignedInClient(ApiFixture.NoClaims);
    private readonly HttpClient _reviewer = api.CreateSignedInClient(Claims.CanReview);
    private readonly HttpClient _editor = api.CreateSignedInClient(Claims.CanEdit);
    private readonly HttpClient _admin = api.CreateSignedInClient(Roles.Admin);

    public async Task InitializeAsync () => _owner.DefaultRequestHeaders.Authorization =
        new AuthenticationHeaderValue("Bearer", (await api.RegisterAndLogin(_ownerEmail)).AccessToken);

    public Task DisposeAsync () => Task.CompletedTask;

    private static string NewName () => $"Product {Guid.NewGuid():N}"[..30];

    private static async Task<T> Read<T> (HttpResponseMessage response, HttpStatusCode expected = HttpStatusCode.OK)
    {
        Assert.Equal(expected, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }

    private static async Task<ProductGetDto> Add (HttpClient client, string name) =>
        await Read<ProductGetDto>(await client.PostAsJsonAsync("/api/products", new { name }), HttpStatusCode.Created);

    private static async Task<ProductGetDto?> FindInList (HttpClient client, Guid id) =>
        (await client.GetFromJsonAsync<ProductGetDto[]>("/api/products"))!.SingleOrDefault(x => x.Id == id);

    private static Task<HttpResponseMessage> Rename (HttpClient client, Guid id, string name) =>
        client.PutAsJsonAsync($"/api/products/{id}", new { id, name });

    [Fact]
    public async Task Private_Product_Should_Only_Be_Seen_By_Its_Owner_And_Who_Looks_After_The_Library ()
    {
        var product = await Add(_owner, NewName());
        var url = $"/api/products/{product.Id}";
        Assert.Equal((true, true), (product.IsPrivate, product.CanChange));
        Assert.Equal(new UserNameDto(await ApiFixture.GetUserId(_owner), _ownerEmail), product.Owner);

        Assert.Null(await FindInList(_someoneElse, product.Id));
        foreach (var refused in new[]
        {
            await _someoneElse.GetAsync(url), await Rename(_someoneElse, product.Id, NewName()), await _someoneElse.DeleteAsync(url)
        })
            Assert.Contains("does not exist", (await Read<ProblemDetails>(refused, HttpStatusCode.NotFound)).Detail);

        foreach (var (client, canChange) in new[] { (_owner, true), (_reviewer, false), (_editor, true), (_admin, true) })
        {
            Assert.Equal(product with { CanChange = canChange }, await FindInList(client, product.Id));
            Assert.Equal(product with { CanChange = canChange }, await client.GetFromJsonAsync<ProductGetDto>(url));
        }

        foreach (var refused in new[] { await Rename(_reviewer, product.Id, NewName()), await _reviewer.DeleteAsync(url) })
            Assert.Equal(
                "Product can only be changed or deleted by its owner or an editor.",
                (await Read<ProblemDetails>(refused, HttpStatusCode.Forbidden)).Detail);

        foreach (var client in new[] { _owner, _editor, _admin })
        {
            var name = NewName();
            // It stays private, and keeps its owner.
            Assert.Equal(product with { Name = name }, await Read<ProductGetDto>(await Rename(client, product.Id, name)));
        }
        Assert.Equal(HttpStatusCode.NoContent, (await _owner.DeleteAsync(url)).StatusCode);
    }

    [Fact]
    public async Task Public_Product_Should_Only_Be_Changed_By_Editors ()
    {
        foreach (var creator in new[] { _editor, _admin })
        {
            var product = await Add(creator, NewName());
            var url = $"/api/products/{product.Id}";
            Assert.Equal((false, null, true), (product.IsPrivate, product.Owner, product.CanChange));

            foreach (var client in new[] { _owner, _reviewer })
            {
                Assert.False((await FindInList(client, product.Id))!.CanChange);
                foreach (var refused in new[] { await Rename(client, product.Id, NewName()), await client.DeleteAsync(url) })
                    Assert.StartsWith(
                        "A public product can only be changed or deleted by an editor",
                        (await Read<ProblemDetails>(refused, HttpStatusCode.Forbidden)).Detail);
            }

            await Read<ProductGetDto>(await Rename(_editor, product.Id, NewName()));
            Assert.Equal(HttpStatusCode.NoContent, (await _admin.DeleteAsync(url)).StatusCode);
        }
    }

    [Fact]
    public async Task Search_Should_Only_Find_Private_Products_Of_The_Owner_Of_The_Dish ()
    {
        var product = await Add(_owner, NewName());
        var dish = await Read<DishDto>(
            await _owner.PostAsJsonAsync("/api/dishes", await api.NewDish($"Soup {Guid.NewGuid():N}")), HttpStatusCode.Created);
        async Task<IEnumerable<Guid>> Search (HttpClient client, Guid? dishId = null) =>
            (await Read<IdNameDto<Guid>[]>(await client.GetAsync($"/api/products/search?text={product.Name}&dishId={dishId}"))).Select(x => x.Id);

        Assert.Equal([product.Id], await Search(_owner));
        Assert.Equal([product.Id], await Search(_owner, dish.Id));
        foreach (var client in new[] { _someoneElse, _reviewer, _editor, _admin })
            Assert.Empty(await Search(client));
        Assert.Equal([product.Id], await Search(_admin, dish.Id));

        // Nobody learns from the search which private dishes there are.
        foreach (var (client, dishId) in new[] { (_someoneElse, dish.Id), (_editor, dish.Id), (_owner, Guid.NewGuid()) })
            await Read<ProblemDetails>(await client.GetAsync($"/api/products/search?text=a&dishId={dishId}"), HttpStatusCode.NotFound);
    }
}
