using PieceOfCake.Application.DishFeature.Services;
using PieceOfCake.Contracts.DishFeature;
using PieceOfCake.Contracts.IngredientFeature;
using PieceOfCake.Core.Common.Enumerations;
using PieceOfCake.Core.Common.Paging;
using PieceOfCake.Core.DishFeature.Entities;
using PieceOfCake.Core.DishFeature.Specifications;
using PieceOfCake.Core.IngredientFeature.Entities;
using PieceOfCake.Core.IngredientFeature.Specifications;

namespace PieceOfCake.DAL.Tests;

/// <summary>
/// Loads lists page by page. The position of a page is compared by the database, so this needs a real one.
/// </summary>
public class PagingTests(SqlServerFixture sqlServer) : DatabaseTests(sqlServer)
{
    private static readonly CancellationToken None = CancellationToken.None;

    private async Task AddProducts (TestUser owner, params string[] names)
    {
        using var unitOfWork = NewUnitOfWork();
        foreach (var name in names)
            unitOfWork.ProductRepository.Insert(
                (await Product.CreateAsync(owner.Id, name, Visibility.Private, Resources, unitOfWork, None)).Value);
        await unitOfWork.SaveAsync(None);
    }

    /// <summary>
    /// Each dish has two ingredients and two meal types, which are several rows in the result of the query.
    /// </summary>
    private async Task AddDishes (params string[] names)
    {
        using var unitOfWork = NewUnitOfWork();
        var unit = (await unitOfWork.MeasureUnitRepository.GetAsync(None)).First().Id;
        var mealTypes = (await unitOfWork.MealOfTheDayTypeRepository.GetAsync(None)).Take(2).Select(x => x.Id).ToArray();
        using var service = new DishService(Resources, NewUnitOfWork(), CurrentUser);
        foreach (var name in names)
            Assert.True((await service.CreateAsync(new DishCreateDto
            {
                Name = name, Description = "Description", ServingSize = 2, MealOfTheDayTypeIds = mealTypes,
                IngredientsDtos =
                [
                    new IngredientCreateDto { Quantity = 1, MeasureUnitId = unit, ProductName = "Tahini" },
                    new IngredientCreateDto { Quantity = 2, MeasureUnitId = unit, ProductName = "Sumac" }
                ]
            }, None)).IsSuccess);
    }

    private PageRequest<Product> OwnProducts (int size, PagePosition? after = null) =>
        new(size) { Filter = new ProductOwnedBySpecification(CurrentUser.Id), After = after };

    private async Task<Page<Product>> GetPage (PageRequest<Product> request)
    {
        using var unitOfWork = NewUnitOfWork();
        return await unitOfWork.ProductRepository.GetPageAsync(request, None);
    }

    /// <summary>
    /// The position goes through its token, like it does between the app and the API.
    /// </summary>
    private PagePosition? SendBack (PagePosition? end) =>
        end is null ? null : PagePosition.FromToken(end.ToToken(), Resources).Value;

    private async Task<List<Product>> GetAllPages (PageRequest<Product> request)
    {
        var products = new List<Product>();
        do
        {
            var page = await GetPage(request);
            Assert.InRange(page.Items.Count, 1, request.Size);
            products.AddRange(page.Items);
            request = request with { After = SendBack(page.End) };
        } while (request.After is not null);
        return products;
    }

    private static IEnumerable<string> Names (IEnumerable<Product> products) => products.Select(x => x.Name.Value);

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(20)]
    public async Task Pages_Should_Have_Every_Item_Once_And_Sorted (int size)
    {
        // Names that .NET and SQL Server could sort in another way.
        await AddProducts(CurrentUser, "Ябълка", "co-op", "apple", "Ракия", "coop", "Éclair", "ябълков сок", "Zest", "Æble", "10 eggs", "2 eggs", "eclair b");

        var pages = await GetAllPages(OwnProducts(size));

        Assert.Equal(12, pages.Select(x => x.Id).Distinct().Count());
        Assert.Equal(12, pages.Count);
        Assert.Equal(Names((await GetPage(OwnProducts(50))).Items), Names(pages));
        Assert.Equal(["apple", "Zest", "Ракия", "Ябълка"], Names(pages).Where(x => x is "apple" or "Zest" or "Ракия" or "Ябълка"));
    }

    [Fact]
    public async Task Dishes_With_The_Same_Name_Should_Come_Once_And_With_All_Their_Data ()
    {
        await AddDishes("Soup", "soup", "Soup", "Salad", "SOUP", "Soup", "Таратор", "Таратор");
        var request = new PageRequest<Dish>(3) { Filter = new DishOwnedBySpecification(CurrentUser.Id) };
        var pages = new List<Page<Dish>>();
        do
        {
            using var unitOfWork = NewUnitOfWork();
            pages.Add(await unitOfWork.DishRepository.GetPageAsync(request with { After = SendBack(pages.LastOrDefault()?.End) }, None));
        } while (pages[^1].End is not null);

        Assert.Equal([3, 3, 2], pages.Select(x => x.Items.Count));
        var dishes = pages.SelectMany(x => x.Items).ToList();
        Assert.Equal(8, dishes.Select(x => x.Id).Distinct().Count());
        Assert.Equal(["salad", "soup", "soup", "soup", "soup", "soup", "таратор", "таратор"], dishes.Select(x => x.Name.Value.ToLowerInvariant()));
        Assert.All(dishes, dish =>
        {
            Assert.Equal(["Sumac", "Tahini"], dish.Ingredients.Select(x => x.Product.Name.Value).Order());
            Assert.Equal(2, dish.MealOfTheDayTypes.Count());
        });
    }

    [Fact]
    public async Task Changes_Between_Two_Pages_Should_Not_Skip_Or_Repeat_Others ()
    {
        await AddProducts(CurrentUser, "B", "C", "D", "E", "F", "G");
        var first = await GetPage(OwnProducts(3));
        Assert.Equal(["B", "C", "D"], Names(first.Items));

        // One before the position is deleted and two are added. An offset would be wrong by one now.
        await Delete("B");
        await AddProducts(CurrentUser, "A", "Aa");
        Assert.Equal(["E", "F", "G"], Names((await GetPage(OwnProducts(3, SendBack(first.End)))).Items));

        // The last item itself moves to the end of the list.
        await Rename("D", "Z");
        Assert.Equal(["E", "F", "G", "Z"], Names((await GetPage(OwnProducts(4, SendBack(first.End)))).Items));

        // And then it is gone.
        await Delete("Z");
        Assert.Equal(["E", "F", "G"], Names((await GetPage(OwnProducts(3, SendBack(first.End)))).Items));
    }

    private async Task Delete (string name)
    {
        using var unitOfWork = NewUnitOfWork();
        unitOfWork.ProductRepository.Delete((await GetOwn(unitOfWork.ProductRepository.GetPageAsync(OwnProducts(50), None), name)));
        await unitOfWork.SaveAsync(None);
    }

    private async Task Rename (string name, string newName)
    {
        using var unitOfWork = NewUnitOfWork();
        var product = await GetOwn(unitOfWork.ProductRepository.GetPageAsync(OwnProducts(50), None), name);
        Assert.True((await product.UpdateAsync(newName, Resources, unitOfWork, None)).IsSuccess);
        await unitOfWork.SaveAsync(None);
    }

    private static async Task<Product> GetOwn (Task<Page<Product>> page, string name) =>
        (await page).Items.Single(x => x.Name.Value == name);

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(20)]
    public async Task Best_Matches_Should_Come_First (int size)
    {
        await AddProducts(CurrentUser, "Brown sumac", "Sumac seeds", "Apple sumac", "sumac", "Sumac flakes", "Tahini");

        var found = await GetAllPages(OwnProducts(size) with { Text = "SUMAC" });

        Assert.Equal(["sumac", "Sumac flakes", "Sumac seeds", "Apple sumac", "Brown sumac"], Names(found));
    }

    [Theory]
    [InlineData("%", "50% cocoa", "Milk 2%")]
    [InlineData("[a", "[a] brand")]
    [InlineData("_")]
    public async Task Text_Should_Not_Be_Read_As_A_Pattern (string text, params string[] expected)
    {
        await AddProducts(CurrentUser, "Milk 2%", "50% cocoa", "[a] brand", "Tahini");

        Assert.Equal(expected, Names((await GetPage(OwnProducts(20) with { Text = text })).Items));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(20)]
    public async Task Own_Items_Should_Come_Before_Better_Matches_Of_Others (int size)
    {
        await AddProducts(await AddUser("other@example.com"), "Sumac", "Brown sumac", "Sumac flakes");
        await AddProducts(CurrentUser, "Wild sumac", "Sumac seeds", "Tahini");
        var request = new PageRequest<Product>(size)
        {
            Filter = new ProductIsPrivateSpecification(),
            First = new ProductOwnedBySpecification(CurrentUser.Id)
        };

        Assert.Equal(
            ["Sumac seeds", "Wild sumac", "Sumac", "Sumac flakes", "Brown sumac"],
            Names(await GetAllPages(request with { Text = "sumac" })));
        Assert.Equal(
            ["Sumac seeds", "Tahini", "Wild sumac", "Brown sumac", "Sumac", "Sumac flakes"],
            Names(await GetAllPages(request)));
    }

    [Fact]
    public async Task Only_A_Page_With_More_Behind_It_Should_Have_An_End ()
    {
        await AddProducts(CurrentUser, "A", "B", "C");

        Assert.NotNull((await GetPage(OwnProducts(2))).End);
        Assert.Null((await GetPage(OwnProducts(3))).End);
        var empty = await GetPage(OwnProducts(3) with { Text = "sumac" });
        Assert.Empty(empty.Items);
        Assert.Null(empty.End);
    }

    [Fact]
    public async Task List_Without_A_Filter_Should_Have_Everything ()
    {
        using var unitOfWork = NewUnitOfWork();
        var all = await unitOfWork.MeasureUnitRepository.GetAsync(None);

        var page = await unitOfWork.MeasureUnitRepository.GetPageAsync(new PageRequest<MeasureUnit>(50), None);

        Assert.Equal(all.Select(x => x.Name.Value).Order(StringComparer.OrdinalIgnoreCase), page.Items.Select(x => x.Name.Value));
    }
}
