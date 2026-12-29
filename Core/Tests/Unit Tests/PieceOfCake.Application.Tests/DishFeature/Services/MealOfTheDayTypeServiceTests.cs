using AutoFixture;
using CSharpFunctionalExtensions;
using NSubstitute;
using PieceOfCake.Contracts.DishFeature;
using PieceOfCake.Application.DishFeature.Services;
using PieceOfCake.Core.Common.Persistence;
using PieceOfCake.Core.Common.Specifications;
using PieceOfCake.Core.Common.Resources;
using PieceOfCake.Core.DishFeature.Entities;
using PieceOfCake.Core.MenuFeature.Entities;
using PieceOfCake.Tests.Common.Fakes.Interfaces;

namespace PieceOfCake.Application.Tests.DishFeature.Services;

public class MealOfTheDayTypeServiceTests : TestsBase
{
    private IUnitOfWork _uowMock;
    private IMealOfTheDayTypeRepository _mealOfTheDayTypeRepoMock;
    private MealOfTheDayType _mealOfTheDayTypeMock;
    private IDishRepository _dishRepoMock;
    private IMenuRepository _menuRepoMock;
    private IMealOfTheDayTypeFakes _mealOfTheDayTypeFakes;

    public MealOfTheDayTypeServiceTests()
    {
        _uowMock = Substitute.For<IUnitOfWork>();
        _mealOfTheDayTypeRepoMock = Substitute.For<IMealOfTheDayTypeRepository>();
        _dishRepoMock = Substitute.For<IDishRepository>();
        _menuRepoMock = Substitute.For<IMenuRepository>();
        _uowMock.MealOfTheDayTypeRepository.Returns(_mealOfTheDayTypeRepoMock);
        _uowMock.DishRepository.Returns(_dishRepoMock);
        _uowMock.MenuRepository.Returns(_menuRepoMock);
        _mealOfTheDayTypeRepoMock.FirstOrDefaultAsync(Arg.Any<Specification<MealOfTheDayType>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(null as MealOfTheDayType));
        _mealOfTheDayTypeMock = Substitute.For<MealOfTheDayType>();
        _mealOfTheDayTypeFakes = GetRequiredService<IMealOfTheDayTypeFakes>();
    }

    [Fact]
    public async Task Get_Should_Return_User_Error_If_Id_Is_Not_Found()
    {
        var notExistingId = Fixture.Create<Guid>();
        _mealOfTheDayTypeRepoMock.GetByIdAsync(Arg.Is(notExistingId), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(null as MealOfTheDayType));

        var sut = new MealOfTheDayTypeService(Resources, _uowMock);

        var result = await sut.GetByIdAsync(notExistingId, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(string.Format("Element with Id={0} does not exist.", notExistingId), result.Error);
    }

    [Fact]
    public async Task Get_Should_Return_MealOfTheDayType_If_Id_Is_Found()
    {
        var id = Fixture.Create<Guid>();
        var breakfast = _mealOfTheDayTypeFakes.Breakfast;
        _mealOfTheDayTypeRepoMock.GetByIdAsync(id, CancellationToken.None)
            .Returns(Task.FromResult(breakfast));

        var sut = new MealOfTheDayTypeService(Resources, _uowMock);

        var result = await sut.GetByIdAsync(id, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Value);
    }

    [Fact]
    public async Task GetAll_Should_Return_Two_Products()
    {
        var breakfast = _mealOfTheDayTypeFakes.Breakfast;
        var lunch = _mealOfTheDayTypeFakes.Lunch;
        _mealOfTheDayTypeRepoMock.GetAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new MealOfTheDayType[] { breakfast, lunch } as IReadOnlyCollection<MealOfTheDayType>));

        var sut = new MealOfTheDayTypeService(Resources, _uowMock);

        var result = await sut.GetAllAsync(CancellationToken.None);

        Assert.True(result.Count == 2);
        Assert.Collection(result,
            product1 =>
            {
                Assert.Equal(breakfast.Id, product1.Id);
                Assert.Equal(breakfast.Name.Value, product1.Name);
            },
            product2 =>
            {
                Assert.Equal(lunch.Id, product2.Id);
                Assert.Equal(lunch.Name.Value, product2.Name);
            });
    }


    [Fact]
    public async Task Create_Should_Succseed_If_Data_Is_Valid()
    {
        //Arrange
        var createDto = Fixture.Create<MealOfTheDayTypeCreateDto>();

        var sut = new MealOfTheDayTypeService(Resources, _uowMock);

        //Act
        var result = await sut.CreateAsync(createDto, CancellationToken.None);

        //Assert
        _mealOfTheDayTypeRepoMock.Received(1).Insert(Arg.Any<MealOfTheDayType>());
        _uowMock.Received(1).SaveAsync(Arg.Any<CancellationToken>());
        Assert.True(result.IsSuccess);
        Assert.Equal(createDto.Name, result.Value.Name);
    }


    [Fact]
    public async Task Update_Should_Return_User_Error_If_Id_Is_Not_Found()
    {
        var notExistingId = Fixture.Create<Guid>();
        _mealOfTheDayTypeRepoMock.GetByIdAsync(notExistingId, CancellationToken.None)
            .Returns(Task.FromResult(null as MealOfTheDayType));

        var sut = new MealOfTheDayTypeService(Resources, _uowMock);

        var result = await sut.UpdateAsync(new MealOfTheDayTypeUpdateDto() { Id = notExistingId, Name = Fixture.Create<string>() }, CancellationToken.None);

        _mealOfTheDayTypeRepoMock.DidNotReceiveWithAnyArgs().Insert(default);
        await _uowMock.DidNotReceiveWithAnyArgs().SaveAsync(default);
        Assert.True(result.IsFailure);
        Assert.Equal($"Element with Id={notExistingId} does not exist.", result.Error);
    }

    [Fact]
    public async Task Update_Should_Succseed_If_Id_Is_Found()
    {
        //Arrange
        var id = Fixture.Create<Guid>();
        var updatedName = Fixture.Create<string>();
        var breakfast = _mealOfTheDayTypeFakes.Breakfast;
        var dinner = _mealOfTheDayTypeFakes.Dinner;
        _mealOfTheDayTypeMock.UpdateAsync(Arg.Is(updatedName), Arg.Any<IResources>(), Arg.Any<IUnitOfWork>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(dinner));
        _mealOfTheDayTypeRepoMock.GetByIdAsync(Arg.Is(id), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(breakfast));
        var sut = new MealOfTheDayTypeService(Resources, _uowMock);

        //Act
        var result = await sut.UpdateAsync(new MealOfTheDayTypeUpdateDto() { Id = id, Name = updatedName }, CancellationToken.None);

        //Assert
        _mealOfTheDayTypeRepoMock.Received(1).Update(Arg.Any<MealOfTheDayType>());
        await _uowMock.Received(1).SaveAsync(Arg.Any<CancellationToken>());
        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Value);
    }

    [Fact]
    public async Task Delete_Should_Return_User_Error_If_Id_Is_Not_Found()
    {
        var notExistingId = Fixture.Create<Guid>();
        _mealOfTheDayTypeRepoMock.GetByIdAsync(Arg.Is(notExistingId), CancellationToken.None)
            .Returns(Task.FromResult(null as MealOfTheDayType));
        var sut = new MealOfTheDayTypeService(Resources, _uowMock);

        var result = await sut.DeleteAsync(notExistingId, CancellationToken.None);

        _mealOfTheDayTypeRepoMock.DidNotReceiveWithAnyArgs().Delete(default);
        await _uowMock.DidNotReceiveWithAnyArgs().SaveAsync(default);
        Assert.True(result.IsFailure);
        Assert.Equal(string.Format("Element with Id={0} does not exist.", notExistingId), result.Error);
    }

    [Theory]
    [InlineData(1, 0, "1 dish")]
    [InlineData(0, 2, "2 menus")]
    [InlineData(3, 1, "3 dishes and 1 menu")]
    public async Task Delete_Should_Fail_If_MealOfTheDayType_Is_In_Use(int dishes, int menus, string expected)
    {
        var id = Fixture.Create<Guid>();
        _mealOfTheDayTypeRepoMock.GetByIdAsync(id, CancellationToken.None)
            .Returns(Task.FromResult(_mealOfTheDayTypeMock));
        _dishRepoMock.CountAsync(Arg.Any<Specification<Dish>>(), Arg.Any<CancellationToken>())
            .Returns(dishes);
        _menuRepoMock.CountAsync(Arg.Any<Specification<Menu>>(), Arg.Any<CancellationToken>())
            .Returns(menus);
        var sut = new MealOfTheDayTypeService(Resources, _uowMock);

        var result = await sut.DeleteAsync(id, CancellationToken.None);

        _mealOfTheDayTypeRepoMock.DidNotReceiveWithAnyArgs().Delete(default);
        await _uowMock.DidNotReceiveWithAnyArgs().SaveAsync(default);
        Assert.True(result.IsFailure);
        Assert.Equal($"Meal type can't be deleted, because it is used in {expected}.", result.Error);
    }

    [Fact]
    public async Task Delete_Should_Succseed_If_Id_Is_Found()
    {
        var id = Fixture.Create<Guid>();
        _mealOfTheDayTypeRepoMock.GetByIdAsync(id, CancellationToken.None)
            .Returns(Task.FromResult(_mealOfTheDayTypeMock));

        var sut = new MealOfTheDayTypeService(Resources, _uowMock);

        var result = await sut.DeleteAsync(id, CancellationToken.None);

        _mealOfTheDayTypeRepoMock.Received(1).Delete(Arg.Any<MealOfTheDayType>());
        await _uowMock.Received(1).SaveAsync(Arg.Any<CancellationToken>());
        Assert.True(result.IsSuccess);
    }

    private MealOfTheDayType[] ArrangeThreeMeals()
    {
        MealOfTheDayType[] meals = [_mealOfTheDayTypeFakes.Breakfast, _mealOfTheDayTypeFakes.Lunch, _mealOfTheDayTypeFakes.Dinner];
        MealOfTheDayType.Arrange(meals);
        _mealOfTheDayTypeRepoMock.GetAsync(Arg.Any<CancellationToken>()).Returns(meals.Reverse().ToArray());
        return meals;
    }

    [Theory]
    [InlineData(1, "Lunch, Breakfast, Dinner")]
    [InlineData(2, "Breakfast, Lunch, Dinner")]
    [InlineData(3, "Breakfast, Dinner, Lunch")]
    [InlineData(int.MinValue + 1, "Lunch, Breakfast, Dinner")]
    [InlineData(int.MaxValue, "Breakfast, Dinner, Lunch")]
    public async Task Move_Should_Return_The_New_Order(int position, string expected)
    {
        var meals = ArrangeThreeMeals();
        var sut = new MealOfTheDayTypeService(Resources, _uowMock);

        var result = await sut.MoveAsync(meals[1].Id, position, CancellationToken.None);

        Assert.Equal(expected, string.Join(", ", result.Value.Select(x => x.Name)));
        Assert.Equal([1, 2, 3], meals.Select(x => x.Position).Order());
        await _uowMock.Received(1).SaveAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Move_Should_Fail_If_Id_Is_Not_Found()
    {
        ArrangeThreeMeals();
        var notExistingId = Fixture.Create<Guid>();

        var result = await new MealOfTheDayTypeService(Resources, _uowMock).MoveAsync(notExistingId, 1, CancellationToken.None);

        Assert.Equal($"Element with Id={notExistingId} does not exist.", result.Error);
        await _uowMock.DidNotReceiveWithAnyArgs().SaveAsync(default);
    }

    [Fact]
    public async Task New_MealOfTheDayType_Should_Come_Last()
    {
        ArrangeThreeMeals();
        MealOfTheDayType? created = null;
        _mealOfTheDayTypeRepoMock.Insert(Arg.Do<MealOfTheDayType>(x => created = x));

        await new MealOfTheDayTypeService(Resources, _uowMock).CreateAsync(new MealOfTheDayTypeCreateDto { Name = "A snack" }, CancellationToken.None);

        Assert.Equal(4, created?.Position);
    }
}
