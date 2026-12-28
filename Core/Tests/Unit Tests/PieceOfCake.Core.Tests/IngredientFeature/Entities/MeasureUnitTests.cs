using AutoFixture;
using NSubstitute;
using PieceOfCake.Core.Common;
using PieceOfCake.Core.Common.Persistence;
using PieceOfCake.Core.Common.Specifications;
using PieceOfCake.Core.IngredientFeature.Entities;
using PieceOfCake.Tests.Common;

namespace PieceOfCake.Core.Tests.IngredientFeature.Entities;

public class MeasureUnitTests : TestsBase
{
    private readonly IUnitOfWork _uowMock;
    private readonly IMeasureUnitRepository _measureUnitRepoMock;

    public MeasureUnitTests()
    {
        _uowMock = Substitute.For<IUnitOfWork>();
        _measureUnitRepoMock = Substitute.For<IMeasureUnitRepository>();

        _uowMock.MeasureUnitRepository.Returns(_measureUnitRepoMock);
        _measureUnitRepoMock.FirstOrDefaultAsync(Arg.Any<Specification<MeasureUnit>>(), Arg.Any<CancellationToken>())
            .Returns(null as MeasureUnit);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData(null)]
    public async Task Create_Should_Return_User_Error_If_Created_Without_Name (string? measureUnitName)
    {
        var measureUnit = await MeasureUnit.CreateAsync(measureUnitName, Resources, _uowMock, CancellationToken.None);
        Assert.True(measureUnit.IsFailure);
        Assert.Equal("Measure Unit must have a name.", measureUnit.Error);
    }

    [Fact]
    public async Task Create_Should_Return_User_Error_If_Name_Exceeds_Symbols_Count_Limit ()
    {
        var measureUnit = await MeasureUnit.CreateAsync(Fixture.CreateStringOfLength(Constants.FIFTY + 1), Resources, _uowMock, CancellationToken.None);
        Assert.True(measureUnit.IsFailure);
        Assert.Equal($"{Resources.CommonTerms.MeasureUnit} name can't be longer than {Constants.FIFTY} characters.", measureUnit.Error);
    }

    [Fact]
    public async Task Create_Should_Return_User_Error_If_Name_Already_Exists ()
    {
        //Arrange
        var alreadyExistingName = Fixture.Create<string>();
        var measureUnitResult = await MeasureUnit.CreateAsync(alreadyExistingName, Resources, _uowMock, CancellationToken.None);
        _measureUnitRepoMock.FirstOrDefaultAsync(Arg.Any<Specification<MeasureUnit>>(), Arg.Any<CancellationToken>())
            .Returns(measureUnitResult.Value);

        //Act
        var result = await MeasureUnit.CreateAsync(alreadyExistingName, Resources, _uowMock, CancellationToken.None);

        //Assert
        Assert.True(result.IsFailure);
        Assert.Equal($"The name {alreadyExistingName} is already in use.", result.Error);
    }

    [Fact]
    public async Task Create_Should_Succseed_If_Name_Meets_Requirenements ()
    {
        //Arrange
        var validName = Fixture.CreateStringOfLength(Constants.FIFTY);
        
        //Act
        var result = await MeasureUnit.CreateAsync(validName, Resources, _uowMock, CancellationToken.None);

        //Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(validName, result.Value.Name.Value);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData(null)]
    public async Task Update_Should_Return_User_Error_If_Updated_Without_Name (string? measureUnitName)
    {
        var name = Fixture.Create<string>();
        var measureUnitResult = await MeasureUnit.CreateAsync(name, Resources, _uowMock, CancellationToken.None);
        var measureUnit = measureUnitResult.Value;
        _measureUnitRepoMock.FirstOrDefaultAsync(Arg.Any<Specification<MeasureUnit>>(), Arg.Any<CancellationToken>())
            .Returns(measureUnit);

        //Act
        var result = await measureUnit.UpdateAsync(measureUnitName, Resources, _uowMock, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Measure Unit must have a name.", result.Error);
    }

    [Fact]
    public async Task Update_Should_Return_User_Error_If_Name_Exceeds_Symbols_Count_Limit ()
    {
        //Arrange
        var name = Fixture.Create<string>();
        var measureUnit = await MeasureUnit.CreateAsync(name, Resources, _uowMock, CancellationToken.None);
        _measureUnitRepoMock.FirstOrDefaultAsync(Arg.Any<Specification<MeasureUnit>>(), Arg.Any<CancellationToken>())
            .Returns(measureUnit.Value);

        //Act
        var result = await measureUnit.Value.UpdateAsync(Fixture.CreateStringOfLength(Constants.FIFTY + 1), Resources, _uowMock, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal($"{Resources.CommonTerms.MeasureUnit} name can't be longer than {Constants.FIFTY} characters.", result.Error);
    }

    [Fact]
    public async Task Update_Should_Return_User_Error_If_Name_Already_Exists ()
    {
        //Arrange
        var name = Fixture.Create<string>();
        var measureUnit = await MeasureUnit.CreateAsync(name, Resources, _uowMock, CancellationToken.None);
        var other = await MeasureUnit.CreateAsync(name, Resources, _uowMock, CancellationToken.None);
        _measureUnitRepoMock.FirstOrDefaultAsync(Arg.Any<Specification<MeasureUnit>>(), Arg.Any<CancellationToken>())
            .Returns(other.Value);

        //Act
        var result = await measureUnit.Value.UpdateAsync(name, Resources, _uowMock, CancellationToken.None);

        //Assert
        Assert.True(result.IsFailure);
        Assert.Equal($"The name {name} is already in use.", result.Error);
    }

    [Fact]
    public async Task Update_Should_Succseed_If_Name_Meets_Requirenements ()
    {
        //Arrange
        var name = Fixture.CreateStringOfLength(Constants.FIFTY);
        var measureUnit = await MeasureUnit.CreateAsync(name, Resources, _uowMock, CancellationToken.None);
        var updatedName = Fixture.CreateStringOfLength(Constants.TWO);

        //Act
        var result = await measureUnit.Value.UpdateAsync(updatedName, Resources, _uowMock, CancellationToken.None);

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
        var entity = (await MeasureUnit.CreateAsync("Carrot", Resources, _uowMock, CancellationToken.None)).Value;
        _measureUnitRepoMock.FirstOrDefaultAsync(Arg.Any<Specification<MeasureUnit>>(), Arg.Any<CancellationToken>())
            .Returns(entity);

        //Act
        var result = await entity.UpdateAsync(updatedName, Resources, _uowMock, CancellationToken.None);

        //Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(updatedName, entity.Name.Value);
    }
}
