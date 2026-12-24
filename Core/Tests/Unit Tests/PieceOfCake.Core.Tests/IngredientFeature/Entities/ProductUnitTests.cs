using AutoFixture;
using NSubstitute;
using PieceOfCake.Core.Common;
using PieceOfCake.Core.Common.Persistence;
using PieceOfCake.Core.Common.ValueObjects;
using PieceOfCake.Core.IngredientFeature.Entities;
using PieceOfCake.Tests.Common;
using System.Linq.Expressions;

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
        _productRepoMock.FirstOrDefaultAsync(Arg.Any<CancellationToken>(), Arg.Any<Expression<Func<Product, bool>>>())
            .Returns(null as Product);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData(null)]
    public async Task Create_Should_Return_User_Error_If_Created_Without_Name (string? productName)
    {
        var productResult = await Product.CreateAsync(productName, Resources, _uowMock, CancellationToken.None);
        Assert.True(productResult.IsFailure);
        Assert.Equal("Product must have name.", productResult.Error);
    }

    [Fact]
    public async Task Create_Should_Return_User_Error_If_Name_Exceeds_Symbols_Count_Limit ()
    {
        var productResult = await Product.CreateAsync(Fixture.CreateStringOfLength(Constants.FIFTY + 1), Resources, _uowMock, CancellationToken.None);
        Assert.True(productResult.IsFailure);
        Assert.Equal($"{Resources.CommonTerms.Product} name should not exceed {Constants.FIFTY} symbols.", productResult.Error);
    }

    [Fact]
    public async Task Create_Should_Return_User_Error_If_Name_Already_Exists ()
    {
        //Arrange
        var alreadyExistingName = Fixture.Create<string>();

        _nameMock.Value.Returns(alreadyExistingName);
        _productMock.Name.Returns(_nameMock);

        _productRepoMock.FirstOrDefaultAsync(Arg.Any<CancellationToken>(), Arg.Any<Expression<Func<Product, bool>>>())
            .Returns(_productMock);

        //Act
        var productResult = await Product.CreateAsync(alreadyExistingName, Resources, _uowMock, CancellationToken.None);

        //Assert
        Assert.True(productResult.IsFailure);
        Assert.Equal($"An entity with name {alreadyExistingName} already exist.", productResult.Error);
    }

    [Fact]
    public async Task Create_Should_Succseed_If_Name_Meets_Requirenements ()
    {
        //Arrange
        var validName = Fixture.CreateStringOfLength(Constants.FIFTY);
        _productRepoMock.FirstOrDefaultAsync(Arg.Any<CancellationToken>(), Arg.Any<Expression<Func<Product, bool>>>())
            .Returns(null as Product);

        //Act
        var result = await Product.CreateAsync(validName, Resources, _uowMock, CancellationToken.None);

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
        var product = await Product.CreateAsync(Fixture.Create<string>(), Resources, _uowMock, CancellationToken.None);
        _productRepoMock.FirstOrDefaultAsync(Arg.Any<CancellationToken>(), Arg.Any<Expression<Func<Product, bool>>>())
            .Returns(product.Value);

        //Act
        var result = await product.Value.UpdateAsync(productName, Resources, _uowMock, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal($"{Resources.CommonTerms.Product} must have name.", result.Error);
    }

    [Fact]
    public async Task Update_Should_Return_User_Error_If_Name_Exceeds_Symbols_Count_Limit ()
    {
        //Arrange
        var name = Fixture.Create<string>();
        var product = await Product.CreateAsync(name, Resources, _uowMock, CancellationToken.None);
        _productRepoMock.FirstOrDefaultAsync(Arg.Any<CancellationToken>(), Arg.Any<Expression<Func<Product, bool>>>())
            .Returns(product.Value);

        //Act
        var result = await product.Value.UpdateAsync(Fixture.CreateStringOfLength(Constants.FIFTY + 1), Resources, _uowMock, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal($"{Resources.CommonTerms.Product} name should not exceed {Constants.FIFTY} symbols.", result.Error);
    }

    [Fact]
    public async Task Update_Should_Return_User_Error_If_Name_Already_Exists ()
    {
        //Arrange
        var product = await Product
            .CreateAsync(Fixture.Create<string>(), Resources, _uowMock, CancellationToken.None);
        var alreadyExistingName = Fixture.Create<string>();
        _nameMock.Value.Returns(alreadyExistingName);
        _productMock.Name.Returns(_nameMock);
        _productRepoMock.FirstOrDefaultAsync(Arg.Any<CancellationToken>(), Arg.Any<Expression<Func<Product, bool>>>())
            .Returns(_productMock);

        //Act
        var result = await product.Value.UpdateAsync(alreadyExistingName, Resources, _uowMock, CancellationToken.None);

        //Assert
        Assert.True(result.IsFailure);
        Assert.Equal($"An entity with name {alreadyExistingName} already exist.", result.Error);
    }

    [Fact]
    public async Task Update_Should_Succseed_If_Name_Meets_Requirenements ()
    {
        //Arrange
        var name = Fixture.CreateStringOfLength(Constants.FIFTY);
        var product = await Product.CreateAsync(name, Resources, _uowMock, CancellationToken.None);
        _productRepoMock.FirstOrDefaultAsync(Arg.Any<CancellationToken>(), Arg.Any<Expression<Func<Product, bool>>>())
            .Returns(null as Product);

        //Act
        var updatedName = Fixture.CreateStringOfLength(Constants.TWO);
        var result = await product.Value.UpdateAsync(updatedName, Resources, _uowMock, CancellationToken.None);

        //Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(updatedName, result.Value.Name.Value);
    }
}
