using AutoFixture;
using NSubstitute;
using PieceOfCake.Core.Common;
using PieceOfCake.Core.Common.Persistence;
using PieceOfCake.Core.Common.Specifications;
using PieceOfCake.Core.DishFeature.Entities;
using PieceOfCake.Tests.Common;

namespace PieceOfCake.Core.Tests.DishFeature.Entities;

public class MealOfTheDayTypeTests : TestsBase
{
    private readonly IUnitOfWork _uowMock;
    private readonly IMealOfTheDayTypeRepository _mealTypeRepoMock;

    public MealOfTheDayTypeTests()
    {
        _uowMock = Substitute.For<IUnitOfWork>();
        _mealTypeRepoMock = Substitute.For<IMealOfTheDayTypeRepository>();

        _uowMock.MealOfTheDayTypeRepository.Returns(_mealTypeRepoMock);
        _mealTypeRepoMock.FirstOrDefaultAsync(Arg.Any<Specification<MealOfTheDayType>>(), Arg.Any<CancellationToken>())
            .Returns(null as MealOfTheDayType);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData(null)]
    public async Task Create_Should_Return_User_Error_If_Created_Without_Name (string? name)
    {
        var mealType = await MealOfTheDayType.Create(name, Resources, _uowMock, CancellationToken.None);
        Assert.True(mealType.IsFailure);
        Assert.Equal($"{Resources.CommonTerms.MealOfTheDayType} must have a name.", mealType.Error);
    }

    [Fact]
    public async Task Create_Should_Return_User_Error_If_Name_Exceeds_Symbols_Count_Limit ()
    {
        var mealType = await MealOfTheDayType.Create(Fixture.CreateStringOfLength(Constants.FIFTY + 1), Resources, _uowMock, CancellationToken.None);
        Assert.True(mealType.IsFailure);
        Assert.Equal($"{Resources.CommonTerms.MealOfTheDayType} name can't be longer than {Constants.FIFTY} characters.", mealType.Error);
    }

    [Fact]
    public async Task Create_Should_Return_User_Error_If_Name_Already_Exists ()
    {
        //Arrange
        var alreadyExistingName = Fixture.Create<string>();
        var mealType = await MealOfTheDayType.Create(alreadyExistingName, Resources, _uowMock, CancellationToken.None);
        _mealTypeRepoMock.FirstOrDefaultAsync(Arg.Any<Specification<MealOfTheDayType>>(), Arg.Any<CancellationToken>())
            .Returns(mealType.Value);

        //Act
        var result = await MealOfTheDayType.Create(alreadyExistingName, Resources, _uowMock, CancellationToken.None);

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
        var result = await MealOfTheDayType.Create(validName, Resources, _uowMock, CancellationToken.None);

        //Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(validName, result.Value.Name.Value);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData(null)]
    public async Task Update_Should_Return_User_Error_If_Updated_Without_Name (string? updatedName)
    {
        var name = Fixture.Create<string>();
        var mealType = await MealOfTheDayType.Create(name, Resources, _uowMock, CancellationToken.None);
        _mealTypeRepoMock.FirstOrDefaultAsync(Arg.Any<Specification<MealOfTheDayType>>(), Arg.Any<CancellationToken>())
            .Returns(mealType.Value);

        //Act
        var result = await mealType.Value.UpdateAsync(updatedName, Resources, _uowMock, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal($"{Resources.CommonTerms.MealOfTheDayType} must have a name.", result.Error);
    }

    [Fact]
    public async Task Update_Should_Return_User_Error_If_Name_Exceeds_Symbols_Count_Limit ()
    {
        //Arrange
        var name = Fixture.Create<string>();
        var mealType = await MealOfTheDayType.Create(name, Resources, _uowMock, CancellationToken.None);
        _mealTypeRepoMock.FirstOrDefaultAsync(Arg.Any<Specification<MealOfTheDayType>>(), Arg.Any<CancellationToken>())
            .Returns(mealType.Value);

        //Act
        var result = await mealType.Value.UpdateAsync(Fixture.CreateStringOfLength(Constants.FIFTY + 1), Resources, _uowMock, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal($"{Resources.CommonTerms.MealOfTheDayType} name can't be longer than {Constants.FIFTY} characters.", result.Error);
    }

    [Fact]
    public async Task Update_Should_Return_User_Error_If_Name_Already_Exists ()
    {
        //Arrange
        var name = Fixture.Create<string>();
        var mealType = await MealOfTheDayType.Create(name, Resources, _uowMock, CancellationToken.None);
        var other = await MealOfTheDayType.Create(name, Resources, _uowMock, CancellationToken.None);
        _mealTypeRepoMock.FirstOrDefaultAsync(Arg.Any<Specification<MealOfTheDayType>>(), Arg.Any<CancellationToken>())
            .Returns(other.Value);

        //Act
        var result = await mealType.Value.UpdateAsync(name, Resources, _uowMock, CancellationToken.None);

        //Assert
        Assert.True(result.IsFailure);
        Assert.Equal($"The name {name} is already in use.", result.Error);
    }

    [Fact]
    public async Task Update_Should_Succseed_If_Name_Meets_Requirenements ()
    {
        //Arrange
        var name = Fixture.CreateStringOfLength(Constants.FIFTY);
        var measureUnit = await MealOfTheDayType.Create(name, Resources, _uowMock, CancellationToken.None);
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
        var entity = (await MealOfTheDayType.Create("Carrot", Resources, _uowMock, CancellationToken.None)).Value;
        _mealTypeRepoMock.FirstOrDefaultAsync(Arg.Any<Specification<MealOfTheDayType>>(), Arg.Any<CancellationToken>())
            .Returns(entity);

        //Act
        var result = await entity.UpdateAsync(updatedName, Resources, _uowMock, CancellationToken.None);

        //Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(updatedName, entity.Name.Value);
    }

    [Fact]
    public async Task InOrder_Should_Use_The_Position_And_Then_The_Name ()
    {
        async Task<MealOfTheDayType> New (string name) =>
            (await MealOfTheDayType.Create(name, Resources, _uowMock, CancellationToken.None)).Value;
        var (breakfast, lunch, dinner) = (await New("Breakfast"), await New("Lunch"), await New("Dinner"));
        MealOfTheDayType[] all = [dinner, lunch, breakfast];

        // Without a position yet.
        Assert.Equal([breakfast, dinner, lunch], all.InOrder());

        MealOfTheDayType.Arrange([breakfast, lunch, dinner]);
        Assert.Equal([1, 2, 3], new[] { breakfast, lunch, dinner }.Select(x => x.Position));
        Assert.Equal([breakfast, lunch, dinner], all.InOrder());
    }
}
