using AutoFixture;
using NSubstitute;
using PieceOfCake.Contracts.AccountFeature;
using PieceOfCake.Contracts.MenuFeature;
using PieceOfCake.Application.MenuFeature.Services;
using PieceOfCake.Core.Common.Persistence;
using PieceOfCake.Core.Common.Specifications;
using PieceOfCake.Core.DishFeature.Entities;
using PieceOfCake.Core.MenuFeature.Entities;
using PieceOfCake.Core.MenuFeature.ValueObjects;
using PieceOfCake.Tests.Common.Fakes.Interfaces;

namespace PieceOfCake.Application.Tests.MenuFeature.Services;

public class MenuServiceTests : TestsBase
{
    private IUnitOfWork _uowMock;
    private IMealOfTheDayTypeRepository _mealOfTheDayTypeRepoMock;
    private IDishRepository _dishRepoMock;
    private IMenuRepository _menuRepoMock;
    private IDishFakes _dishFakes;
    private IMealOfTheDayTypeFakes _mealOfTheDayTypeFakes;
    private Menu _menuFake;

    public MenuServiceTests()
    {
        _uowMock = Substitute.For<IUnitOfWork>();
        _mealOfTheDayTypeRepoMock = Substitute.For<IMealOfTheDayTypeRepository>();
        _dishRepoMock = Substitute.For<IDishRepository>();
        _menuRepoMock = Substitute.For<IMenuRepository>();

        _uowMock.MealOfTheDayTypeRepository.Returns(_mealOfTheDayTypeRepoMock);
        _uowMock.DishRepository.Returns(_dishRepoMock);
        _uowMock.MenuRepository.Returns(_menuRepoMock);

        _dishFakes = GetRequiredService<IDishFakes>();
        _mealOfTheDayTypeFakes = GetRequiredService<IMealOfTheDayTypeFakes>();

        var breakfastMealType = _mealOfTheDayTypeFakes.Breakfast;
        var startDate = DateTime.Now;
        var endDate = DateTime.Now.AddDays(0);
        var mealTypes = new MealOfTheDayType[]
        {
            breakfastMealType
        };
        _menuFake = Menu.Create(Guid.NewGuid(), startDate, endDate, [MenuPerson.ForUser(Guid.NewGuid())], mealTypes, Resources).Value;
    }

    [Fact]
    public async Task Get_Should_Return_Error_If_Id_Is_Not_Found()
    {
        //Arrange
        var unknownId = Fixture.Create<Guid>();
        _menuRepoMock.GetByIdAsync(Arg.Is(unknownId), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(null as Menu));

        //Act
        var sut = new MenuService(Resources, _uowMock, CurrentUser);
        var result = await sut.GetByIdAsync(unknownId, CancellationToken.None);

        //Assert
        Assert.True(result.IsFailure);
        Assert.Equal($"Element with Id={unknownId} does not exist.", result.Error);
    }

    [Fact]
    public async Task Get_Should_Return_Menu_If_Id_Is_Found()
    {
        //Arrange
        var id = Fixture.Create<Guid>();
        
        _menuRepoMock.GetByIdAsync(Arg.Is(id), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(_menuFake));

        _dishRepoMock.GetAsync(Arg.Any<Specification<Dish>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new Dish[] { _dishFakes.Breakfast() } as IReadOnlyCollection<Dish>));

        _mealOfTheDayTypeRepoMock.GetAsync(Arg.Any<Specification<MealOfTheDayType>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new MealOfTheDayType[] { _mealOfTheDayTypeFakes.Breakfast } as IReadOnlyCollection<MealOfTheDayType>));

        //The _menuFake is used, because NSubstitute can only mock vitual methods on classes.
        await _menuFake.GenerateCalendar(_dishRepoMock, Resources, CancellationToken.None);

        //Act
        var sut = new MenuService(Resources, _uowMock, CurrentUser);
        var result = await sut.GetByIdAsync(id, CancellationToken.None);

        //Assert
        Assert.True(result.IsSuccess);
        var dto = result.Value;
        Assert.Equal(dto.StartDate, _menuFake.Duration.StartDate);
        Assert.Equal(dto.EndDate, _menuFake.Duration.EndDate);
        Assert.Equal(1, _menuFake.Duration.DaysDifference);
        Assert.Equal(dto.NumberOfPeople, _menuFake.NumberOfPeople);
        Assert.Collection(dto.MealOfTheDayTypes,
            mt =>
            {
                var expected = _menuFake.MealOfTheDayTypes.First();
                Assert.Equal(expected.Id, mt.Id);
                Assert.Equal(expected.Name, mt.Name);
            });
        Assert.Collection(dto.CalendarItems,
            ci =>
            {
                var expectedCalendarItem = _menuFake.Calendar.First();
                var expectedMealOfTheDayType = expectedCalendarItem.MealOfTheDayTypes.First();
                var exptectedDish = _menuFake.Dishes.First();
                Assert.Equal(expectedCalendarItem.Date, ci.Date);
                var mealTypeResult = ci.MealOfTheDayTypeDtos.First();
                Assert.Equal(expectedMealOfTheDayType.Id, mealTypeResult.Id);
                Assert.Equal(_mealOfTheDayTypeFakes.Breakfast.Name, mealTypeResult.Name);
                var dishResult = mealTypeResult.Dishes.First();
                Assert.Equal(exptectedDish.Id, dishResult.Id);
                Assert.Equal(exptectedDish.Name, dishResult.Name);
            });
    }

    [Fact]
    public async Task Create_Should_Return_Error_If_Data_Is_Invalid()
    {
        //Arrange
        var createDto = new MenuCreateDto
        {
            StartDate = DateTime.Now,
            EndDate = DateTime.Now.AddDays(1),
            People = [new(Guid.NewGuid())],
            MealOfTheDayTypes = []
        };

        //Act
        var sut = new MenuService(Resources, _uowMock, CurrentUser);
        var result = await sut.CreateAsync(createDto, CancellationToken.None);

        //Assert
        Assert.True(result.IsFailure);
        Assert.Equal($"It is impossible to have a menu without at least one meal type.", result.Error);
        _menuRepoMock.DidNotReceiveWithAnyArgs().Insert(default);
        await _uowMock.DidNotReceiveWithAnyArgs().SaveAsync(default);
    }

    [Fact]
    public async Task Create_And_Update_Should_Return_Error_If_Meal_Type_Is_Not_Found()
    {
        //Arrange
        var unknownId = Guid.NewGuid();
        var createDto = new MenuCreateDto
        {
            StartDate = DateTime.Now,
            EndDate = DateTime.Now.AddDays(1),
            People = [new(Guid.NewGuid())],
            MealOfTheDayTypes = [_mealOfTheDayTypeFakes.Breakfast.Id, unknownId]
        };
        var updateDto = new MenuUpdateDto
        {
            Id = _menuFake.Id,
            StartDate = DateTime.Now,
            EndDate = DateTime.Now.AddDays(1),
            NumberOfPeople = 1,
            MealOfTheDayTypes = [_mealOfTheDayTypeFakes.Breakfast.Id, unknownId]
        };
        _menuRepoMock.GetByIdAsync(Arg.Is(_menuFake.Id), Arg.Any<CancellationToken>())
            .Returns(_menuFake);
        _mealOfTheDayTypeRepoMock.GetAsync(Arg.Any<Specification<MealOfTheDayType>>(), Arg.Any<CancellationToken>())
            .Returns(new MealOfTheDayType[] { _mealOfTheDayTypeFakes.Breakfast });

        //Act
        var sut = new MenuService(Resources, _uowMock, CurrentUser);
        var created = await sut.CreateAsync(createDto, CancellationToken.None);
        var updated = await sut.UpdateAsync(updateDto, CancellationToken.None);

        //Assert
        Assert.All([created, updated], result =>
        {
            Assert.True(result.IsFailure);
            Assert.Equal($"Element with Id={unknownId} does not exist.", result.Error);
        });
        await _uowMock.DidNotReceiveWithAnyArgs().SaveAsync(default);
    }

    [Fact]
    public async Task Create_Should_Succseed_If_Data_Is_Valid()
    {
        //Arrange
        var userId = Guid.NewGuid();
        var createDto = new MenuCreateDto
        {
            StartDate = DateTime.Now,
            EndDate = DateTime.Now.AddDays(1),
            People = [new(userId), new(Name: "Maria")],
            MealOfTheDayTypes = [_mealOfTheDayTypeFakes.Breakfast.Id]
        };
        _uowMock.UserRepository.GetNamesAsync(default!, default)
            .ReturnsForAnyArgs(new Dictionary<Guid, string> { [userId] = "Anna", [CurrentUser.Id] = "Owner" });

        _mealOfTheDayTypeRepoMock.GetAsync(Arg.Any<Specification<MealOfTheDayType>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new MealOfTheDayType[] { _mealOfTheDayTypeFakes.Breakfast }
            as IReadOnlyCollection<MealOfTheDayType>));

        //Act
        var sut = new MenuService(Resources, _uowMock, CurrentUser);
        var result = await sut.CreateAsync(createDto, CancellationToken.None);

        //Assert
        _menuRepoMock.Received(1).Insert(Arg.Any<Menu>());
        await _uowMock.Received(1).SaveAsync(default);
        Assert.True(result.IsSuccess);
        var resultDto = result.Value;
        Assert.Equal(DateOnly.FromDateTime(createDto.StartDate),  resultDto.StartDate);
        Assert.Equal(DateOnly.FromDateTime(createDto.EndDate),  resultDto.EndDate);
        Assert.Equal(2,  resultDto.DaysDifference);
        Assert.Equal(2, resultDto.NumberOfPeople);
        Assert.Equal(new UserNameDto(CurrentUser.Id, "Owner"), resultDto.Owner);
        Assert.Equal(
            [new MenuPersonGetDto(1, userId, "Anna"), new MenuPersonGetDto(2, null, "Maria")],
            resultDto.People);
        Assert.Collection(resultDto.MealOfTheDayTypes,
            mt =>
            {
                Assert.Equal(_mealOfTheDayTypeFakes.Breakfast.Id, mt.Id);
                Assert.Equal(_mealOfTheDayTypeFakes.Breakfast.Name, mt.Name);
            });
    }

    [Fact]
    public async Task Update_Should_Return_Error_If_Id_Is_Not_Found()
    {
        //Arrange
        var unknownId = Fixture.Create<Guid>();
        var updateDto = new MenuUpdateDto
        {
            Id = unknownId,
            StartDate = DateTime.Now,
            EndDate = DateTime.Now.AddDays(1),
            NumberOfPeople = 1,
            MealOfTheDayTypes = [_mealOfTheDayTypeFakes.Breakfast.Id]
        };
        _menuRepoMock.GetByIdAsync(Arg.Is(unknownId), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(null as Menu));

        //Act
        var sut = new MenuService(Resources, _uowMock, CurrentUser);
        var result = await sut.UpdateAsync(updateDto, CancellationToken.None);

        //Assert
        _menuRepoMock.DidNotReceiveWithAnyArgs().Insert(default);
        await _uowMock.DidNotReceiveWithAnyArgs().SaveAsync(default);
        Assert.True(result.IsFailure);
        Assert.Equal($"Element with Id={unknownId} does not exist.", result.Error);
    }

    [Fact]
    public async Task Update_Should_Succseed_If_Data_Is_Valid()
    {
        //Arrange
        var updateDto = new MenuUpdateDto
        {
            Id = Guid.NewGuid(),
            StartDate = DateTime.Now,
            EndDate = DateTime.Now.AddDays(1),
            NumberOfPeople = 1,
            MealOfTheDayTypes = [_mealOfTheDayTypeFakes.Breakfast.Id]
        };

        var menuFake = Menu.Create(
            Guid.NewGuid(),
            startDate: updateDto.StartDate.AddDays(-1),
            endDate: updateDto.EndDate.AddDays(-1),
            people: [MenuPerson.ForUser(Guid.NewGuid())],
            mealOfTheDayTypes: [_mealOfTheDayTypeFakes.Dinner],
            Resources).Value;

        _menuRepoMock
            .GetByIdAsync(Arg.Is(updateDto.Id), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(menuFake));

        _mealOfTheDayTypeRepoMock.GetAsync(Arg.Any<Specification<MealOfTheDayType>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new MealOfTheDayType[] { _mealOfTheDayTypeFakes.Breakfast }
            as IReadOnlyCollection<MealOfTheDayType>));

        //Act
        var sut = new MenuService(Resources, _uowMock, CurrentUser);
        var result = await sut.UpdateAsync(updateDto, CancellationToken.None);

        //Assert
        await _menuRepoMock.Received(1)
            .GetByIdAsync(Arg.Is(updateDto.Id), Arg.Any<CancellationToken>());
        _menuRepoMock.Received(1).Update(Arg.Any<Menu>());
        await _uowMock.Received(1).SaveAsync(default);
        Assert.True(result.IsSuccess);
        var resultDto = result.Value;
        Assert.Equal(DateOnly.FromDateTime(updateDto.StartDate), resultDto.StartDate);
        Assert.Equal(DateOnly.FromDateTime(updateDto.EndDate), resultDto.EndDate);
        Assert.Equal(2, resultDto.DaysDifference);
        Assert.Equal(updateDto.NumberOfPeople, resultDto.NumberOfPeople);
        Assert.Collection(resultDto.MealOfTheDayTypes,
            mt =>
            {
                Assert.Equal(_mealOfTheDayTypeFakes.Breakfast.Id, mt.Id);
                Assert.Equal(_mealOfTheDayTypeFakes.Breakfast.Name, mt.Name);
            });
    }

    [Fact]
    public async Task GenerateDishesList_Should_Return_Error_If_Id_Is_Not_Found()
    {
        //Arrange
        var unknownId = Fixture.Create<Guid>();
        _menuRepoMock.GetByIdAsync(Arg.Is(unknownId), Arg.Any<CancellationToken>())
            .Returns(null as Menu);

        //Act
        var sut = new MenuService(Resources, _uowMock, CurrentUser);
        var result = await sut.GenerateDishesListAsync(unknownId, CancellationToken.None);

        //Assert
        await _uowMock.DidNotReceiveWithAnyArgs().SaveAsync(default);
        Assert.True(result.IsFailure);
        Assert.Equal($"Element with Id={unknownId} does not exist.", result.Error);
    }

    [Fact]
    public async Task GenerateDishesList_Should_Return_Error_If_There_Are_No_Matching_Dishes()
    {
        //Arrange
        _menuRepoMock.GetByIdAsync(Arg.Is(_menuFake.Id), Arg.Any<CancellationToken>())
            .Returns(_menuFake);
        _dishRepoMock.GetAsync(Arg.Any<Specification<Dish>>(), Arg.Any<CancellationToken>())
            .Returns(Array.Empty<Dish>());

        //Act
        var sut = new MenuService(Resources, _uowMock, CurrentUser);
        var result = await sut.GenerateDishesListAsync(_menuFake.Id, CancellationToken.None);

        //Assert
        await _uowMock.DidNotReceiveWithAnyArgs().SaveAsync(default);
        Assert.True(result.IsFailure);
        Assert.Equal($"Add a dish for these meals first: {_mealOfTheDayTypeFakes.Breakfast.Name}.", result.Error);
    }

    [Fact]
    public async Task GenerateDishesList_Should_Return_Menu_With_Filled_Calendar()
    {
        //Arrange
        var dish = _dishFakes.Breakfast();
        _menuRepoMock.GetByIdAsync(Arg.Is(_menuFake.Id), Arg.Any<CancellationToken>())
            .Returns(_menuFake);
        _dishRepoMock.GetAsync(Arg.Any<Specification<Dish>>(), Arg.Any<CancellationToken>())
            .Returns(new Dish[] { dish });

        //Act
        var sut = new MenuService(Resources, _uowMock, CurrentUser);
        var result = await sut.GenerateDishesListAsync(_menuFake.Id, CancellationToken.None);

        //Assert
        _menuRepoMock.Received(1).Update(_menuFake);
        await _uowMock.Received(1).SaveAsync(Arg.Any<CancellationToken>());
        Assert.True(result.IsSuccess);
        Assert.Equal(_menuFake.Id, result.Value.Id);
        var calendarItem = Assert.Single(result.Value.CalendarItems);
        var mealType = Assert.Single(calendarItem.MealOfTheDayTypeDtos);
        Assert.Equal(_mealOfTheDayTypeFakes.Breakfast.Id, mealType.Id);
        Assert.Equal(_mealOfTheDayTypeFakes.Breakfast.Name, mealType.Name);
        var dishDto = Assert.Single(mealType.Dishes);
        Assert.Equal(dish.Id, dishDto.Id);
        Assert.Equal(dish.Name, dishDto.Name);
    }

    [Fact]
    public async Task Shuffle_Should_Only_Be_Saved_After_The_User_Accepts_It()
    {
        //Arrange
        var dish = _dishFakes.Breakfast();
        _menuRepoMock.GetByIdAsync(Arg.Is(_menuFake.Id), Arg.Any<CancellationToken>())
            .Returns(_menuFake);
        _dishRepoMock.GetAsync(Arg.Any<Specification<Dish>>(), Arg.Any<CancellationToken>())
            .Returns(new Dish[] { dish });
        var today = _menuFake.Duration.StartDate;

        //Act
        var sut = new MenuService(Resources, _uowMock, CurrentUser);
        var proposal = await sut.ShuffleCalendarAsync(_menuFake.Id, new() { Today = today }, CancellationToken.None);

        //Assert
        var mealType = Assert.Single(Assert.Single(proposal.Value).MealOfTheDayTypeDtos);
        Assert.Equal((_mealOfTheDayTypeFakes.Breakfast.Id, _mealOfTheDayTypeFakes.Breakfast.Name.Value), (mealType.Id, mealType.Name));
        Assert.Equal((dish.Id, dish.Name.Value), Assert.Single(mealType.Dishes.Select(x => (x.Id, x.Name))));
        Assert.Empty(_menuFake.Calendar);
        await _uowMock.DidNotReceiveWithAnyArgs().SaveAsync(default);

        //Act
        var saved = await sut.UpdateCalendarAsync(
            _menuFake.Id,
            new() { Today = today, Days = [new(today, [new(mealType.Id, [dish.Id])])] },
            CancellationToken.None);

        //Assert
        Assert.Equal(dish.Name.Value, Assert.Single(Assert.Single(Assert.Single(saved.Value.CalendarItems).MealOfTheDayTypeDtos).Dishes).Name);
        Assert.Single(_menuFake.Calendar);
        _menuRepoMock.Received(1).Update(_menuFake);
        await _uowMock.Received(1).SaveAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Delete_Should_Return_Error_If_Id_Is_Not_Found()
    {
        //Arrange
        var unknownId = Fixture.Create<Guid>();
        _menuRepoMock.GetByIdAsync(Arg.Is(unknownId), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(null as Menu));

        //Act
        var sut = new MenuService(Resources, _uowMock, CurrentUser);
        var result = await sut.DeleteAsync(unknownId, CancellationToken.None);

        //Assert
        _menuRepoMock.DidNotReceiveWithAnyArgs().Delete(default);
        await _uowMock.DidNotReceiveWithAnyArgs().SaveAsync(default);
        Assert.True(result.IsFailure);
        Assert.Equal($"Element with Id={unknownId} does not exist.", result.Error);
    }

    [Fact]
    public async Task Delete_Should_Succseed_If_Id_Is_Found()
    {
        //Arrange
        var id = Fixture.Create<Guid>();

        _menuRepoMock
            .GetByIdAsync(Arg.Is(id), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Substitute.For<Menu>()));

        //Act
        var sut = new MenuService(Resources, _uowMock, CurrentUser);
        var result = await sut.DeleteAsync(id, CancellationToken.None);

        //Assert
        await _menuRepoMock.Received(1)
            .GetByIdAsync(Arg.Is(id), Arg.Any<CancellationToken>());
        _menuRepoMock.Received(1).Delete(Arg.Any<Menu>());
        await _uowMock.Received(1).SaveAsync(default);
        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task Menu_Of_Someone_Else_Should_Look_Missing()
    {
        //Arrange
        var id = _menuFake.Id;
        _menuRepoMock.GetByIdAsync(Arg.Is(id), Arg.Any<CancellationToken>()).Returns(_menuFake);
        var updateDto = new MenuUpdateDto { Id = id, StartDate = DateTime.Now, EndDate = DateTime.Now, NumberOfPeople = 1 };

        //Act
        var sut = new MenuService(Resources, _uowMock, new TestUser(Guid.NewGuid()));
        var errors = new[]
        {
            (await sut.GetByIdAsync(id, CancellationToken.None)).Error,
            (await sut.UpdateAsync(updateDto, CancellationToken.None)).Error,
            (await sut.GenerateDishesListAsync(id, CancellationToken.None)).Error,
            (await sut.ShuffleCalendarAsync(id, new() { Today = default }, CancellationToken.None)).Error,
            (await sut.UpdateCalendarAsync(id, new() { Today = default, Days = [] }, CancellationToken.None)).Error,
            (await sut.DeleteAsync(id, CancellationToken.None)).Error
        };

        //Assert
        Assert.All(errors, error => Assert.Equal($"Element with Id={id} does not exist.", error));
        await _uowMock.DidNotReceiveWithAnyArgs().SaveAsync(default);
    }
}
