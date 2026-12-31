using AutoFixture;
using NSubstitute;
using PieceOfCake.Core.Common;
using PieceOfCake.Core.Common.Enumerations;
using PieceOfCake.Core.Common.Persistence;
using PieceOfCake.Core.Common.Specifications;
using PieceOfCake.Core.Common.ValueObjects;
using PieceOfCake.Core.IngredientFeature.Entities;
using PieceOfCake.Tests.Common;

namespace PieceOfCake.Core.Tests.IngredientFeature.Entities;

public class ProductUnitTests : TestsBase
{
    private IUnitOfWork _uowMock;
    private IProductRepository _productRepoMock;
    private Product _productMock;
    private Name _nameMock;

    public ProductUnitTests()
    {
        _uowMock = Substitute.For<IUnitOfWork>();
        _productRepoMock = Substitute.For<IProductRepository>();
        _productMock = Substitute.For<Product>();
        _nameMock = Substitute.For<Name>();

        _uowMock.ProductRepository.Returns(_productRepoMock);
        _productRepoMock.FirstOrDefaultAsync(Arg.Any<Specification<Product>>(), Arg.Any<CancellationToken>())
            .Returns(null as Product);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData(null)]
    public async Task Create_Should_Return_User_Error_If_Created_Without_Name (string? productName)
    {
        var productResult = await Product.CreateAsync(ownerId: null, productName, Visibility.Public, Resources, _uowMock, CancellationToken.None);
        Assert.True(productResult.IsFailure);
        Assert.Equal("Product must have a name.", productResult.Error);
    }

    [Fact]
    public async Task Create_Should_Return_User_Error_If_Name_Exceeds_Symbols_Count_Limit ()
    {
        var productResult = await Product.CreateAsync(ownerId: null, Fixture.CreateStringOfLength(Constants.FIFTY + 1), Visibility.Public, Resources, _uowMock, CancellationToken.None);
        Assert.True(productResult.IsFailure);
        Assert.Equal($"{Resources.CommonTerms.Product} name can't be longer than {Constants.FIFTY} characters.", productResult.Error);
    }

    [Fact]
    public async Task Create_Should_Return_User_Error_If_Name_Already_Exists ()
    {
        //Arrange
        var alreadyExistingName = Fixture.Create<string>();

        _nameMock.Value.Returns(alreadyExistingName);
        _productMock.Name.Returns(_nameMock);

        _productRepoMock.FirstOrDefaultAsync(Arg.Any<Specification<Product>>(), Arg.Any<CancellationToken>())
            .Returns(_productMock);

        //Act
        var productResult = await Product.CreateAsync(ownerId: null, alreadyExistingName, Visibility.Public, Resources, _uowMock, CancellationToken.None);

        //Assert
        Assert.True(productResult.IsFailure);
        Assert.Equal($"The name {alreadyExistingName} is already in use.", productResult.Error);
    }

    [Fact]
    public async Task Create_Should_Succseed_If_Name_Meets_Requirenements ()
    {
        //Arrange
        var validName = Fixture.CreateStringOfLength(Constants.FIFTY);
        _productRepoMock.FirstOrDefaultAsync(Arg.Any<Specification<Product>>(), Arg.Any<CancellationToken>())
            .Returns(null as Product);

        //Act
        var result = await Product.CreateAsync(ownerId: null, validName, Visibility.Public, Resources, _uowMock, CancellationToken.None);

        //Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(validName, result.Value.Name.Value);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData(null)]
    public async Task Update_Should_Return_User_Error_If_Created_Without_Name (string? productName)
    {
        var product = await Product.CreateAsync(ownerId: null, Fixture.Create<string>(), Visibility.Public, Resources, _uowMock, CancellationToken.None);
        _productRepoMock.FirstOrDefaultAsync(Arg.Any<Specification<Product>>(), Arg.Any<CancellationToken>())
            .Returns(product.Value);

        //Act
        var result = await product.Value.UpdateAsync(productName, Resources, _uowMock, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal($"{Resources.CommonTerms.Product} must have a name.", result.Error);
    }

    [Fact]
    public async Task Update_Should_Return_User_Error_If_Name_Exceeds_Symbols_Count_Limit ()
    {
        //Arrange
        var name = Fixture.Create<string>();
        var product = await Product.CreateAsync(ownerId: null, name, Visibility.Public, Resources, _uowMock, CancellationToken.None);
        _productRepoMock.FirstOrDefaultAsync(Arg.Any<Specification<Product>>(), Arg.Any<CancellationToken>())
            .Returns(product.Value);

        //Act
        var result = await product.Value.UpdateAsync(Fixture.CreateStringOfLength(Constants.FIFTY + 1), Resources, _uowMock, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal($"{Resources.CommonTerms.Product} name can't be longer than {Constants.FIFTY} characters.", result.Error);
    }

    [Fact]
    public async Task Update_Should_Return_User_Error_If_Name_Already_Exists ()
    {
        //Arrange
        var product = await Product
            .CreateAsync(ownerId: null, Fixture.Create<string>(), Visibility.Public, Resources, _uowMock, CancellationToken.None);
        var alreadyExistingName = Fixture.Create<string>();
        _nameMock.Value.Returns(alreadyExistingName);
        _productMock.Name.Returns(_nameMock);
        _productRepoMock.FirstOrDefaultAsync(Arg.Any<Specification<Product>>(), Arg.Any<CancellationToken>())
            .Returns(_productMock);

        //Act
        var result = await product.Value.UpdateAsync(alreadyExistingName, Resources, _uowMock, CancellationToken.None);

        //Assert
        Assert.True(result.IsFailure);
        Assert.Equal($"The name {alreadyExistingName} is already in use.", result.Error);
    }

    [Fact]
    public async Task Update_Should_Succseed_If_Name_Meets_Requirenements ()
    {
        //Arrange
        var name = Fixture.CreateStringOfLength(Constants.FIFTY);
        var product = await Product.CreateAsync(ownerId: null, name, Visibility.Public, Resources, _uowMock, CancellationToken.None);
        _productRepoMock.FirstOrDefaultAsync(Arg.Any<Specification<Product>>(), Arg.Any<CancellationToken>())
            .Returns(null as Product);

        //Act
        var updatedName = Fixture.CreateStringOfLength(Constants.TWO);
        var result = await product.Value.UpdateAsync(updatedName, Resources, _uowMock, CancellationToken.None);

        //Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(updatedName, result.Value.Name.Value);
    }

    [Theory]
    [InlineData("Carrot")]
    [InlineData("carrot")]
    public async Task Update_Should_Succeed_If_Only_The_Entity_Itself_Has_The_Name (string updatedName)
    {
        //Arrange
        var entity = (await Product.CreateAsync(ownerId: null, "Carrot", Visibility.Public, Resources, _uowMock, CancellationToken.None)).Value;
        _productRepoMock.FirstOrDefaultAsync(Arg.Any<Specification<Product>>(), Arg.Any<CancellationToken>())
            .Returns(entity);

        //Act
        var result = await entity.UpdateAsync(updatedName, Resources, _uowMock, CancellationToken.None);

        //Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(updatedName, entity.Name.Value);
    }
}
