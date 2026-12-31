using NSubstitute;
using PieceOfCake.Core.Common.Enumerations;
using PieceOfCake.Core.Common.Persistence;
using PieceOfCake.Core.Common.Specifications;
using PieceOfCake.Core.DishFeature.Entities;
using PieceOfCake.Core.IngredientFeature.Entities;
using PieceOfCake.Core.IngredientFeature.Specifications;
using PieceOfCake.Core.IngredientFeature.ValueObjects;
using PieceOfCake.Tests.Common.Fakes.Interfaces;

namespace PieceOfCake.Core.Tests.IngredientFeature.Entities;

/// <summary>
/// The rules for private and public products with the same name, with repositories that keep everything in memory.
/// </summary>
public class ProductVisibilityTests : TestsBase
{
    private static readonly CancellationToken None = CancellationToken.None;
    private static readonly Guid _anna = Guid.NewGuid(), _boris = Guid.NewGuid();

    private readonly List<Product> _products = [];
    private readonly List<Dish> _dishes = [];
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();

    public ProductVisibilityTests ()
    {
        var products = Substitute.For<IProductRepository>();
        products.FirstOrDefaultAsync(Arg.Any<Specification<Product>>(), Arg.Any<CancellationToken>())
            .Returns(call => _products.FirstOrDefault(call.Arg<Specification<Product>>().IsSatisfiedBy));
        products.GetAsync(Arg.Any<Specification<Product>>(), Arg.Any<CancellationToken>())
            .Returns(call => _products.Where(call.Arg<Specification<Product>>().IsSatisfiedBy).ToArray());
        products.When(x => x.Insert(Arg.Any<Product>())).Do(call => _products.Add(call.Arg<Product>()));
        products.When(x => x.Delete(Arg.Any<Product>())).Do(call => _products.Remove(call.Arg<Product>()));
        _unitOfWork.ProductRepository.Returns(products);

        var dishes = Substitute.For<IDishRepository>();
        dishes.GetAsync(Arg.Any<Specification<Dish>>(), Arg.Any<CancellationToken>())
            .Returns(call => _dishes.Where(call.Arg<Specification<Dish>>().IsSatisfiedBy).ToArray());
        _unitOfWork.DishRepository.Returns(dishes);
    }

    private async Task<string?> TryAdd (Guid? ownerId, string name, Visibility visibility = Visibility.Private)
    {
        var result = await Product.CreateAsync(ownerId, name, visibility, Resources, _unitOfWork, None);
        if (result.IsSuccess)
            _products.Add(result.Value);
        return result.IsFailure ? result.Error : null;
    }

    private async Task<Product> Add (Guid? ownerId, string name, Visibility visibility = Visibility.Private)
    {
        Assert.Null(await TryAdd(ownerId, name, visibility));
        return _products[^1];
    }

    private Dish AddDish (Guid? ownerId, params Product[] products)
    {
        var dish = Dish.Create(
            ownerId, "Dish", "Description", 2, [GetRequiredService<IMealOfTheDayTypeFakes>().Lunch],
            products.Select((x, index) => Ingredient.Create(index + 1, GetRequiredService<IMeasureUnitFakes>().Kg, x, Resources).Value), Resources).Value;
        _dishes.Add(dish);
        return dish;
    }

    [Fact]
    public async Task Private_Name_Should_Only_Be_Taken_By_Public_Products_And_Those_Of_The_Same_Owner ()
    {
        await Add(null, "Salt", Visibility.Public);
        await Add(_anna, "Tahini");

        // Boris can't see the one of Anna, so the answer doesn't give it away.
        await Add(_boris, "Tahini");
        Assert.Equal("The name Tahini is already in use.", await TryAdd(_anna, "Tahini"));
        Assert.Equal("The name Salt is already in use.", await TryAdd(_boris, "Salt"));
        Assert.Equal("The name Salt is already in use.", await TryAdd(_boris, "Salt", Visibility.Public));

        var cumin = await Add(_boris, "Cumin");
        Assert.True((await cumin.UpdateAsync("Tahini", Resources, _unitOfWork, None)).IsFailure);
        Assert.True((await cumin.UpdateAsync("Salt", Resources, _unitOfWork, None)).IsFailure);
        Assert.Equal("Cumin", cumin.Name.Value);
        Assert.True((await cumin.UpdateAsync("Black cumin", Resources, _unitOfWork, None)).IsSuccess);
        Assert.Equal((_boris, Visibility.Private), (cumin.OwnerId, cumin.Visibility));
    }

    [Fact]
    public async Task New_Public_Product_Should_Replace_Private_Ones_With_The_Same_Name ()
    {
        var salt = await Add(null, "Salt", Visibility.Public);
        var (ofAnna, ofBoris) = (await Add(_anna, "Tahini"), await Add(_boris, "Tahini"));
        var (dishOfAnna, dishOfBoris) = (AddDish(_anna, ofAnna, salt), AddDish(_boris, salt, ofBoris));

        // Also the private one of the editor who adds the public one.
        var tahini = await Add(_anna, "Tahini", Visibility.Public);

        Assert.Equal([salt, tahini], _products);
        Assert.Equal([(tahini, 1f), (salt, 2f)], dishOfAnna.Ingredients.Select(x => (x.Product, x.Quantity)));
        Assert.Equal([(salt, 1f), (tahini, 2f)], dishOfBoris.Ingredients.Select(x => (x.Product, x.Quantity)));
        // The recipe is still the same.
        Assert.Equal(Visibility.Private, dishOfAnna.Visibility);
    }

    [Fact]
    public async Task New_Name_Of_A_Public_Product_Should_Replace_Private_Ones_Unless_A_Dish_Has_Both ()
    {
        var paste = await Add(null, "Sesame paste", Visibility.Public);
        var (ofAnna, ofBoris) = (await Add(_anna, "Tahini"), await Add(_boris, "Tahini"));
        AddDish(_anna, ofAnna);
        var both = AddDish(_boris, paste, ofBoris);

        var refused = await paste.UpdateAsync("Tahini", Resources, _unitOfWork, None);

        Assert.Equal(
            "The name Tahini can't be used. It would replace the private products with this name, but then 1 dish would have the same product twice.",
            refused.Error);
        Assert.Equal("Sesame paste", paste.Name.Value);
        Assert.Equal([paste, ofAnna, ofBoris], _products);
        Assert.Equal([ofAnna], _dishes[0].Ingredients.Select(x => x.Product));

        _dishes.Remove(both);
        Assert.True((await paste.UpdateAsync("Tahini", Resources, _unitOfWork, None)).IsSuccess);
        Assert.Equal("Tahini", paste.Name.Value);
        Assert.Equal([paste], _products);
        Assert.Equal([paste], _dishes[0].Ingredients.Select(x => x.Product));
    }

    [Fact]
    public async Task Approved_Dish_Should_Make_Its_Products_Public ()
    {
        var salt = await Add(null, "Salt", Visibility.Public);
        var (tahini, cumin, unused) = (await Add(_anna, "Tahini"), await Add(_anna, "Cumin"), await Add(_anna, "Unused"));
        var ofBoris = await Add(_boris, "Tahini");
        var (dish, dishOfBoris) = (AddDish(_anna, salt, tahini, cumin), AddDish(_boris, ofBoris));

        // Nobody asked for a review yet.
        Assert.True((await dish.ApproveAsync(_boris, DateTimeOffset.UtcNow, Resources, _unitOfWork, None)).IsFailure);
        Assert.Equal((Visibility.Private, Visibility.Private), (dish.Visibility, tahini.Visibility));

        Assert.True(dish.SubmitForApproval(DateTimeOffset.UtcNow).IsSuccess);
        Assert.Equal(Visibility.Private, tahini.Visibility);
        Assert.True((await dish.ApproveAsync(_boris, DateTimeOffset.UtcNow, Resources, _unitOfWork, None)).IsSuccess);

        Assert.Equal(Visibility.Public, dish.Visibility);
        Assert.Equal([salt, tahini, cumin, unused], _products);
        Assert.Equal([Visibility.Public, Visibility.Public, Visibility.Public, Visibility.Private], _products.Select(x => x.Visibility));
        Assert.Equal([tahini], dishOfBoris.Ingredients.Select(x => x.Product));
        Assert.Equal(Visibility.Private, dishOfBoris.Visibility);
    }

    [Fact]
    public async Task Typed_Name_Should_Find_What_The_Dish_Can_Use_Or_Else_Add_A_Private_Product ()
    {
        var salt = await Add(null, "Salt", Visibility.Public);
        var tahini = await Add(_anna, "Tahini");
        async Task<Product> FindOrAdd (Guid? ownerId, string name, ProductForDishSpecification forDish) =>
            (await Product.FindOrAddAsync(ownerId, name, forDish, Resources, _unitOfWork, None)).Value;

        Assert.Same(salt, await FindOrAdd(_boris, "Salt", new(_boris)));
        Assert.Same(tahini, await FindOrAdd(_anna, "Tahini", new(_anna)));
        var added = await FindOrAdd(_boris, "Tahini", new(_boris));
        Assert.Equal([salt, tahini, added], _products);
        Assert.Equal((_boris, Visibility.Private), (added.OwnerId, added.Visibility));

        // Someone deleted their account. Their dish keeps its own private products, but gets no others.
        var (ofNobody, alsoOfNobody) = (await Add(null, "Cumin"), await Add(null, "Sumac"));
        var dish = AddDish(null, ofNobody);
        Assert.Same(ofNobody, await FindOrAdd(null, "Cumin", new(dish)));
        Assert.NotSame(alsoOfNobody, await FindOrAdd(null, "Sumac", new(dish)));
        Assert.True((await Product.FindOrAddAsync(_anna, " ", new(_anna), Resources, _unitOfWork, None)).IsFailure);
    }
}
