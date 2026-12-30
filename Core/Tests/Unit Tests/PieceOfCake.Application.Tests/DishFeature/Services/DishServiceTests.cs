using AutoFixture;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using PieceOfCake.Contracts.DishFeature;
using PieceOfCake.Application.DishFeature.Services;
using PieceOfCake.Contracts.IngredientFeature;
using PieceOfCake.Core.Common.Persistence;
using PieceOfCake.Core.Common.Specifications;
using PieceOfCake.Core.DishFeature.Entities;
using PieceOfCake.Core.DishFeature.Enumerations;
using PieceOfCake.Core.IngredientFeature.Entities;
using PieceOfCake.Core.MenuFeature.Entities;
using PieceOfCake.Tests.Common;
using PieceOfCake.Tests.Common.Fakes.Interfaces;

namespace PieceOfCake.Application.Tests.DishFeature.Services;

public class DishServiceTests : TestsBase
{
    private IUnitOfWork _uowMock;
    private IMealOfTheDayTypeRepository _mealOfTheDayTypeRepoMock;
    private IDishRepository _dishRepoMock;
    private IMeasureUnitRepository _measureUnitRepoMock;
    private IProductRepository _productRepoMock;
    private IMenuRepository _menuRepoMock;
    private IDishFakes _dishFakes;
    private IMealOfTheDayTypeFakes _mealOfTheDayTypeFakes;
    private IIngredientFakes _ingredientFakes;

    public DishServiceTests()
    {
        _uowMock = Substitute.For<IUnitOfWork>();
        _mealOfTheDayTypeRepoMock = Substitute.For<IMealOfTheDayTypeRepository>();
        _measureUnitRepoMock = Substitute.For<IMeasureUnitRepository>();
        _productRepoMock = Substitute.For<IProductRepository>();
        _dishRepoMock = Substitute.For<IDishRepository>();
        _menuRepoMock = Substitute.For<IMenuRepository>();
        
        _uowMock.MealOfTheDayTypeRepository.Returns(_mealOfTheDayTypeRepoMock);
        _uowMock.MeasureUnitRepository.Returns(_measureUnitRepoMock);
        _uowMock.ProductRepository.Returns(_productRepoMock);
        _uowMock.DishRepository.Returns(_dishRepoMock);
        _uowMock.MenuRepository.Returns(_menuRepoMock);

        _dishFakes = GetRequiredService<IDishFakes>();
        _mealOfTheDayTypeFakes = GetRequiredService<IMealOfTheDayTypeFakes>();
        _ingredientFakes = GetRequiredService<IIngredientFakes>();

        _dishRepoMock.FirstOrDefaultAsync(Arg.Any<Specification<Dish>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(null as Dish));
    }

    [Fact]
    public async Task Get_Should_Return_User_Error_If_Id_Is_Not_Found()
    {
        var notExistingId = Fixture.Create<Guid>();
        _dishRepoMock.GetByIdAsync(Arg.Is(notExistingId), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(null as Dish));

        var sut = new DishService(Resources, _uowMock, CurrentUser);
        var result = await sut.GetByIdAsync(notExistingId, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal($"Element with Id={notExistingId} does not exist.", result.Error);
    }

    [Fact]
    public async Task Get_Should_Return_Dish_If_Id_Is_Found()
    {
        var breakfast = Dish.Create(
        Guid.NewGuid(),
        name: TestsConstants.Dishes.BREAKFAST_DISH,
        description: Fixture.Create<string>(),
        servingSize: Fixture.CreateServingSize(),
        mealOfTheDayTypes: [_mealOfTheDayTypeFakes.Breakfast ],
        ingredients: [_ingredientFakes.Two_Kilogram_Of_Peppers],
        Resources).Value;

        _dishRepoMock.GetByIdAsync(breakfast.Id, CancellationToken.None)
            .Returns(Task.FromResult(breakfast));

        var sut = new DishService(Resources, _uowMock, CurrentUser);
        var result = await sut.GetByIdAsync(breakfast.Id, CancellationToken.None);
        var dto = result.Value;

        Assert.True(result.IsSuccess);
        Assert.Equal(breakfast.Id, dto.Id);
        Assert.Equal(breakfast.Name, dto.Name);
        Assert.Equal(breakfast.Description, dto.Description);
        Assert.Equal(breakfast.DishState.State.ToString(), dto.DishState);
        Assert.Equal(breakfast.ServingSize, dto.ServingSize);
        Assert.Collection(dto.MealOfTheDayTypes,
            mt => 
            {
                var breakfastMealType = breakfast.MealOfTheDayTypes.First();
                Assert.Equal(mt.Id, breakfastMealType.Id);
                Assert.Equal(mt.Name, breakfastMealType.Name);
            });
        Assert.Collection(dto.Ingredients,
            ingredient =>
            {
                var randomIngredient = breakfast.Ingredients
                                        .First(x => x.Product.Name == ingredient.Product.Name);
                Assert.Equal(randomIngredient.Quantity, ingredient.Quantity);
                Assert.Equal(randomIngredient.Product.Id, ingredient.Product.Id);
                Assert.Equal(randomIngredient.MeasureUnit.Id, ingredient.MeasureUnit.Id);
            });
    }

    [Fact]
    public async Task GetAll_Should_Only_Return_Own_Dishes()
    {
        var breakfast = NewDish("Breakfast", CurrentUser.Id);
        var lunch = NewDish("Lunch", CurrentUser.Id);
        StoreDishes(breakfast, NewDish("Of someone else"), NewDish("Public", isPublic: true), lunch);

        var sut = new DishService(Resources, _uowMock, CurrentUser);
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

    private Dish NewDish(string name, Guid? ownerId = null, bool isPublic = false)
    {
        var dish = Dish.Create(
            ownerId ?? Guid.NewGuid(), name, "Description", 2,
            [_mealOfTheDayTypeFakes.Breakfast], [_ingredientFakes.Two_Kilogram_Of_Peppers], Resources).Value;
        if (isPublic)
        {
            dish.SubmitForApproval();
            dish.Appove();
        }

        return dish;
    }

    private void StoreDishes(params Dish[] dishes) =>
        _dishRepoMock.GetAsync(Arg.Any<Specification<Dish>>(), Arg.Any<CancellationToken>())
            .Returns(call => dishes.Where(call.Arg<Specification<Dish>>().IsSatisfiedBy).ToArray());

    [Fact]
    public async Task Search_Should_Return_The_Ten_Best_Matches_Of_Own_And_Public_Dishes()
    {
        StoreDishes([
            .. Enumerable.Range(1, 10).Select(x => NewDish($"soup {x:00}", isPublic: true)),
            NewDish("Lentil soup", isPublic: true), NewDish("soup", CurrentUser.Id), NewDish("soup 00"), NewDish("Salad", CurrentUser.Id)]);
        var sut = new DishService(Resources, _uowMock, CurrentUser);

        // Also for an administrator, who has to ask for the private dishes of others.
        var result = await sut.SearchAsync(" soup ", includePrivate: false, CancellationToken.None);
        var withPrivate = await sut.SearchAsync(" soup ", includePrivate: true, CancellationToken.None);

        Assert.Equal(["soup", .. Enumerable.Range(1, 9).Select(x => $"soup {x:00}")], result.Value.Select(x => x.Name));
        Assert.Equal(["soup", .. Enumerable.Range(0, 9).Select(x => $"soup {x:00}")], withPrivate.Value.Select(x => x.Name));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Search_Of_Private_Dishes_Should_Be_Refused_Without_The_Role(bool canEdit)
    {
        var sut = new DishService(Resources, _uowMock, new TestUser(Guid.NewGuid(), CanEdit: canEdit));
        var result = await sut.SearchAsync("soup", includePrivate: true, CancellationToken.None);

        Assert.Equal("Only an administrator can search the private dishes of others.", result.Error);
        await _dishRepoMock.DidNotReceiveWithAnyArgs().GetAsync(default!, default);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    public async Task Search_Without_A_Text_Should_Find_Nothing(string? text)
    {
        Assert.Empty((await new DishService(Resources, _uowMock, CurrentUser).SearchAsync(text, includePrivate: false, CancellationToken.None)).Value);
        await _dishRepoMock.DidNotReceiveWithAnyArgs().GetAsync(default!, default);
    }

    [Fact]
    public async Task Create_Should_Succseed_If_Data_Is_Valid()
    {
        //Arrange
        var breakfast = _mealOfTheDayTypeFakes.Breakfast;
        var pepper = _ingredientFakes.Two_Kilogram_Of_Peppers.Product;
        var kg = _ingredientFakes.Two_Kilogram_Of_Peppers.MeasureUnit;
        var createDto = new DishCreateDto
        {
            Name = Fixture.Create<string>(),
            Description = Fixture.Create<string>(),
            ServingSize = 3,
            MealOfTheDayTypeIds = [breakfast.Id],
            IngredientsDtos = [new IngredientCreateDto
            {
                Quantity = 2,
                MeasureUnitId = kg.Id,
                ProductId = pepper.Id
            }]
        };

        _measureUnitRepoMock.GetAsync(Arg.Any<Specification<MeasureUnit>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new MeasureUnit[] 
            { 
                kg
            } as IReadOnlyCollection<MeasureUnit>));

        _productRepoMock.GetAsync(Arg.Any<Specification<Product>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new Product[]
            {
                pepper
            } as IReadOnlyCollection<Product>));

        _mealOfTheDayTypeRepoMock.GetAsync(Arg.Any<Specification<MealOfTheDayType>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new MealOfTheDayType[]
            {
                breakfast
            } as IReadOnlyCollection<MealOfTheDayType>));

        //Act
        var sut = new DishService(Resources, _uowMock, CurrentUser);
        var result = await sut.CreateAsync(createDto, CancellationToken.None);

        //Assert
        _dishRepoMock.Received(1).Insert(Arg.Any<Dish>());
        _uowMock.Received(1).SaveAsync(Arg.Any<CancellationToken>());
        Assert.True(result.IsSuccess);
        Assert.Equal(createDto.Name, result.Value.Name);
        Assert.Equal(createDto.Description, result.Value.Description);
        Assert.Equal(createDto.ServingSize, result.Value.ServingSize);
        Assert.Equal(DishState.Draft.ToString() , result.Value.DishState);
    }

    [Fact]
    public async Task Create_Should_Return_Error_If_Ingredients_Are_Invalid()
    {
        //Arrange
        var invalidMeasureUnitId = Fixture.Create<Guid>();
        var invalidProductId = Fixture.Create<Guid>();
        var invalidMealOfTheDayTypeId = Fixture.Create<Guid>();
        var breakfast = _mealOfTheDayTypeFakes.Breakfast;
        var pepper = _ingredientFakes.Two_Kilogram_Of_Peppers.Product;
        var kg = _ingredientFakes.Two_Kilogram_Of_Peppers.MeasureUnit;
        var createDto = new DishCreateDto
        {
            Name = Fixture.Create<string>(),
            Description = Fixture.Create<string>(),
            ServingSize = 3,
            MealOfTheDayTypeIds = [invalidMealOfTheDayTypeId],
            IngredientsDtos = [new IngredientCreateDto
            {
                Quantity = 2,
                MeasureUnitId = invalidMeasureUnitId,
                ProductId = invalidProductId
            }]
        };

        _measureUnitRepoMock.GetAsync(Arg.Any<Specification<MeasureUnit>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new MeasureUnit[]
            {
                kg
            } as IReadOnlyCollection<MeasureUnit>));

        _productRepoMock.GetAsync(Arg.Any<Specification<Product>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new Product[]
            {
                pepper
            } as IReadOnlyCollection<Product>));

        _mealOfTheDayTypeRepoMock.GetAsync(Arg.Any<Specification<MealOfTheDayType>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new MealOfTheDayType[]
            {
                breakfast
            } as IReadOnlyCollection<MealOfTheDayType>));

        var expectedError = $"Element with Id={invalidMeasureUnitId} does not exist.; " +
                            $"Element with Id={invalidProductId} does not exist.; " +
                            $"Element with Id={invalidMealOfTheDayTypeId} does not exist.";

        //Act
        var sut = new DishService(Resources, _uowMock, CurrentUser);
        var result = await sut.CreateAsync(createDto, CancellationToken.None);

        //Assert
        _dishRepoMock.DidNotReceiveWithAnyArgs().Insert(default);
        _uowMock.DidNotReceiveWithAnyArgs().SaveAsync(default);
        
        Assert.True(result.IsFailure);
        Assert.Equal(expectedError, result.Error);
    }

    [Fact]
    public async Task Create_Should_Return_Error_If_Ingredient_Quantity_Is_Invalid()
    {
        //Arrange
        var invalidQuantity = -2;
        var breakfast = _mealOfTheDayTypeFakes.Breakfast;
        var pepper = _ingredientFakes.Two_Kilogram_Of_Peppers.Product;
        var kg = _ingredientFakes.Two_Kilogram_Of_Peppers.MeasureUnit;
        var createDto = new DishCreateDto
        {
            Name = Fixture.Create<string>(),
            Description = Fixture.Create<string>(),
            ServingSize = 3,
            MealOfTheDayTypeIds = [breakfast.Id],
            IngredientsDtos = [new IngredientCreateDto
            {
                Quantity = invalidQuantity,
                MeasureUnitId = kg.Id,
                ProductId = pepper.Id
            },
            new IngredientCreateDto
            {
                Quantity = invalidQuantity,
                MeasureUnitId = kg.Id,
                ProductId = pepper.Id
            }]
        };

        _measureUnitRepoMock.GetAsync(Arg.Any<Specification<MeasureUnit>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new MeasureUnit[]
            {
                kg
            } as IReadOnlyCollection<MeasureUnit>));

        _productRepoMock.GetAsync(Arg.Any<Specification<Product>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new Product[]
            {
                pepper
            } as IReadOnlyCollection<Product>));

        _mealOfTheDayTypeRepoMock.GetAsync(Arg.Any<Specification<MealOfTheDayType>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new MealOfTheDayType[]
            {
                breakfast
            } as IReadOnlyCollection<MealOfTheDayType>));

        var expectedError = $"Each quantity must be greater than zero.; " +
                            $"Each quantity must be greater than zero.";

        //Act
        var sut = new DishService(Resources, _uowMock, CurrentUser);
        var result = await sut.CreateAsync(createDto, CancellationToken.None);

        //Assert
        _dishRepoMock.DidNotReceiveWithAnyArgs().Insert(default);
        _uowMock.DidNotReceiveWithAnyArgs().SaveAsync(default);

        Assert.True(result.IsFailure);
        Assert.Equal(expectedError, result.Error);
    }

    [Fact]
    public async Task Create_Should_Return_Error_If_Ingredient_Are_Not_Unique()
    {
        //Arrange
        var breakfast = _mealOfTheDayTypeFakes.Breakfast;
        var pepper = _ingredientFakes.Two_Kilogram_Of_Peppers.Product;
        var kg = _ingredientFakes.Two_Kilogram_Of_Peppers.MeasureUnit;
        var createDto = new DishCreateDto
        {
            Name = Fixture.Create<string>(),
            Description = Fixture.Create<string>(),
            ServingSize = 3,
            MealOfTheDayTypeIds = [breakfast.Id],
            IngredientsDtos = [new IngredientCreateDto
            {
                Quantity = 1,
                MeasureUnitId = kg.Id,
                ProductId = pepper.Id
            },
            new IngredientCreateDto
            {
                Quantity = 2,
                MeasureUnitId = kg.Id,
                ProductId = pepper.Id
            }]
        };

        _measureUnitRepoMock.GetAsync(Arg.Any<Specification<MeasureUnit>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new MeasureUnit[]
            {
                kg
            } as IReadOnlyCollection<MeasureUnit>));

        _productRepoMock.GetAsync(Arg.Any<Specification<Product>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new Product[]
            {
                pepper
            } as IReadOnlyCollection<Product>));

        _mealOfTheDayTypeRepoMock.GetAsync(Arg.Any<Specification<MealOfTheDayType>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new MealOfTheDayType[]
            {
                breakfast
            } as IReadOnlyCollection<MealOfTheDayType>));

        var expectedError = "Each product can only be in the ingredients once.";

        //Act
        var sut = new DishService(Resources, _uowMock, CurrentUser);
        var result = await sut.CreateAsync(createDto, CancellationToken.None);

        //Assert
        _dishRepoMock.DidNotReceiveWithAnyArgs().Insert(default);
        _uowMock.DidNotReceiveWithAnyArgs().SaveAsync(default);

        Assert.True(result.IsFailure);
        Assert.Equal(expectedError, result.Error);
    }

    [Fact]
    public async Task Update_Should_Succseed_If_Data_Is_Valid()
    {
        //Arrange
        var dinnerDish = _dishFakes.Dinner();
        var breakfast = _mealOfTheDayTypeFakes.Breakfast;
        var pepper = _ingredientFakes.Two_Kilogram_Of_Peppers.Product;
        var kg = _ingredientFakes.Two_Kilogram_Of_Peppers.MeasureUnit;
        var updateDto = new DishUpdateDto
        {
            Id = dinnerDish.Id,
            Name = Fixture.Create<string>(),
            Description = Fixture.Create<string>(),
            ServingSize = 3,
            MealOfTheDayTypeIds = [breakfast.Id],
            IngredientsDtos = [new IngredientCreateDto
            {
                Quantity = 2,
                MeasureUnitId = kg.Id,
                ProductId = pepper.Id
            }]
        };

        _measureUnitRepoMock.GetAsync(Arg.Any<Specification<MeasureUnit>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new MeasureUnit[]
            {
                kg
            } as IReadOnlyCollection<MeasureUnit>));

        _productRepoMock.GetAsync(Arg.Any<Specification<Product>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new Product[]
            {
                pepper
            } as IReadOnlyCollection<Product>));

        _mealOfTheDayTypeRepoMock.GetAsync(Arg.Any<Specification<MealOfTheDayType>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new MealOfTheDayType[]
            {
                breakfast
            } as IReadOnlyCollection<MealOfTheDayType>));

        _dishRepoMock.GetByIdAsync(
            Arg.Is(updateDto.Id),
            Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(dinnerDish));

        //Act
        var sut = new DishService(Resources, _uowMock, CurrentUser);
        var result = await sut.UpdateAsync(updateDto, CancellationToken.None);

        //Assert
        _dishRepoMock.Received(1).Update(Arg.Any<Dish>());
        _uowMock.Received(1).SaveAsync(Arg.Any<CancellationToken>());
        Assert.True(result.IsSuccess);
        Assert.Equal(updateDto.Name, result.Value.Name);
        Assert.Equal(updateDto.Description, result.Value.Description);
        Assert.Equal(updateDto.ServingSize, result.Value.ServingSize);
        Assert.Equal(DishState.Draft.ToString(), result.Value.DishState);
        Assert.Collection(result.Value.MealOfTheDayTypes,
            mealType =>
            {
                Assert.Equal(updateDto.MealOfTheDayTypeIds.First(), mealType.Id);
                Assert.Equal(breakfast.Name, mealType.Name);
            });
        Assert.Collection(result.Value.Ingredients,
            ingredient =>
            {
                var expectedIngredient = updateDto.IngredientsDtos.First();
                Assert.Equal(expectedIngredient.Quantity, ingredient.Quantity);
                Assert.Equal(expectedIngredient.ProductId, ingredient.Product.Id);
                Assert.Equal(expectedIngredient.MeasureUnitId, ingredient.MeasureUnit.Id);
            });
    }

    [Fact]
    public async Task Update_Should_Propagate_Save_Failure()
    {
        //Arrange
        var dinnerDish = _dishFakes.Dinner();
        var breakfast = _mealOfTheDayTypeFakes.Breakfast;
        var ingredient = _ingredientFakes.Two_Kilogram_Of_Peppers;
        var updateDto = new DishUpdateDto
        {
            Id = dinnerDish.Id,
            Name = Fixture.Create<string>(),
            Description = Fixture.Create<string>(),
            ServingSize = 3,
            MealOfTheDayTypeIds = [breakfast.Id],
            IngredientsDtos = [new IngredientCreateDto
            {
                Quantity = 2,
                MeasureUnitId = ingredient.MeasureUnit.Id,
                ProductId = ingredient.Product.Id
            }]
        };

        _measureUnitRepoMock.GetAsync(Arg.Any<Specification<MeasureUnit>>(), Arg.Any<CancellationToken>())
            .Returns(new MeasureUnit[] { ingredient.MeasureUnit });
        _productRepoMock.GetAsync(Arg.Any<Specification<Product>>(), Arg.Any<CancellationToken>())
            .Returns(new Product[] { ingredient.Product });
        _mealOfTheDayTypeRepoMock.GetAsync(Arg.Any<Specification<MealOfTheDayType>>(), Arg.Any<CancellationToken>())
            .Returns(new MealOfTheDayType[] { breakfast });
        _dishRepoMock.GetByIdAsync(Arg.Is(updateDto.Id), Arg.Any<CancellationToken>())
            .Returns(dinnerDish);
        _uowMock.SaveAsync(Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException());

        //Act & Assert
        var sut = new DishService(Resources, _uowMock, CurrentUser);
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => sut.UpdateAsync(updateDto, CancellationToken.None));
    }

    [Fact]
    public async Task Update_Should_Return_Error_If_Id_Not_Found()
    {
        //Arrange
        var invalidDishId = Fixture.Create<Guid>();
        var breakfast = _mealOfTheDayTypeFakes.Breakfast;
        var pepper = _ingredientFakes.Two_Kilogram_Of_Peppers.Product;
        var kg = _ingredientFakes.Two_Kilogram_Of_Peppers.MeasureUnit;
        var updateDto = new DishUpdateDto
        {
            Id = invalidDishId,
            Name = Fixture.Create<string>(),
            Description = Fixture.Create<string>(),
            ServingSize = 3,
            MealOfTheDayTypeIds = [breakfast.Id],
            IngredientsDtos = [new IngredientCreateDto
            {
                Quantity = 2,
                MeasureUnitId = kg.Id,
                ProductId = pepper.Id
            }]
        };

        _dishRepoMock.GetByIdAsync(
            Arg.Is(updateDto.Id),
            Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(null as Dish));

        //Act
        var sut = new DishService(Resources, _uowMock, CurrentUser);
        var result = await sut.UpdateAsync(updateDto, CancellationToken.None);

        //Assert
        _dishRepoMock.DidNotReceiveWithAnyArgs().Update(default);
        _uowMock.DidNotReceiveWithAnyArgs().SaveAsync(default);
        Assert.True(result.IsFailure);
        Assert.Equal($"Element with Id={updateDto.Id} does not exist.", result.Error);
    }


    [Fact]
    public async Task Update_Should_Return_Error_If_Ingredients_Are_Invalid()
    {
        //Arrange
        var invalidMeasureUnitId = Fixture.Create<Guid>();
        var invalidProductId = Fixture.Create<Guid>();
        var invalidMealOfTheDayTypeId = Fixture.Create<Guid>();
        var breakfast = _mealOfTheDayTypeFakes.Breakfast;
        var pepper = _ingredientFakes.Two_Kilogram_Of_Peppers.Product;
        var kg = _ingredientFakes.Two_Kilogram_Of_Peppers.MeasureUnit;
        var updateDto = new DishUpdateDto
        {
            Id = Fixture.Create<Guid>(),
            Name = Fixture.Create<string>(),
            Description = Fixture.Create<string>(),
            ServingSize = 3,
            MealOfTheDayTypeIds = [invalidMealOfTheDayTypeId],
            IngredientsDtos = [new IngredientCreateDto
            {
                Quantity = 2,
                MeasureUnitId = invalidMeasureUnitId,
                ProductId = invalidProductId
            }]
        };

        _measureUnitRepoMock.GetAsync(Arg.Any<Specification<MeasureUnit>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new MeasureUnit[]
            {
                kg
            } as IReadOnlyCollection<MeasureUnit>));

        _productRepoMock.GetAsync(Arg.Any<Specification<Product>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new Product[]
            {
                pepper
            } as IReadOnlyCollection<Product>));

        _mealOfTheDayTypeRepoMock.GetAsync(Arg.Any<Specification<MealOfTheDayType>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new MealOfTheDayType[]
            {
                breakfast
            } as IReadOnlyCollection<MealOfTheDayType>));

        _dishRepoMock.GetByIdAsync(
            Arg.Is(updateDto.Id),
            Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(_dishFakes.Dinner()));

        var expectedError = $"Element with Id={invalidMeasureUnitId} does not exist.; " +
                            $"Element with Id={invalidProductId} does not exist.; " +
                            $"Element with Id={invalidMealOfTheDayTypeId} does not exist.";

        //Act
        var sut = new DishService(Resources, _uowMock, CurrentUser);
        var result = await sut.UpdateAsync(updateDto, CancellationToken.None);

        //Assert
        _dishRepoMock.DidNotReceiveWithAnyArgs().Update(default);
        _uowMock.DidNotReceiveWithAnyArgs().SaveAsync(default);

        Assert.True(result.IsFailure);
        Assert.Equal(expectedError, result.Error);
    }

    [Fact]
    public async Task Delete_Should_Return_Error_If_Id_Is_Not_Found()
    {
        var notExistingId = Fixture.Create<Guid>();
        _dishRepoMock.GetByIdAsync(Arg.Is(notExistingId), CancellationToken.None)
            .Returns(Task.FromResult(null as Dish));
        var sut = new DishService(Resources, _uowMock, CurrentUser);
        var result = await sut.DeleteAsync(notExistingId, CancellationToken.None);

        _dishRepoMock.DidNotReceiveWithAnyArgs().Delete(default);
        await _uowMock.DidNotReceiveWithAnyArgs().SaveAsync(default);
        Assert.True(result.IsFailure);
        Assert.Equal($"Element with Id={notExistingId} does not exist.", result.Error);
    }

    [Fact]
    public async Task Delete_Should_Return_Error_If_Dish_Is_In_Use()
    {
        var id = Fixture.Create<Guid>();
        _dishRepoMock.GetByIdAsync(Arg.Is(id), CancellationToken.None)
            .Returns(Task.FromResult(_dishFakes.Breakfast()));
        _menuRepoMock.CountAsync(Arg.Any<Specification<Menu>>(), Arg.Any<CancellationToken>())
            .Returns(2);

        var sut = new DishService(Resources, _uowMock, CurrentUser);
        var result = await sut.DeleteAsync(id, CancellationToken.None);

        _dishRepoMock.DidNotReceiveWithAnyArgs().Delete(default);
        await _uowMock.DidNotReceiveWithAnyArgs().SaveAsync(default);
        Assert.True(result.IsFailure);
        Assert.Equal("Dish can't be deleted, because it is used in 2 menus.", result.Error);
    }

    [Fact]
    public async Task Delete_Should_Succseed_If_Id_Is_Found()
    {
        var id = Fixture.Create<Guid>();
        _dishRepoMock.GetByIdAsync(Arg.Is(id), CancellationToken.None)
            .Returns(Task.FromResult(_dishFakes.Breakfast()));

        var sut = new DishService(Resources, _uowMock, CurrentUser);
        var result = await sut.DeleteAsync(id, CancellationToken.None);

        _dishRepoMock.Received(1).Delete(Arg.Any<Dish>());
        await _uowMock.Received(1).SaveAsync(Arg.Any<CancellationToken>());
        Assert.True(result.IsSuccess);
    }

    [Theory]
    [InlineData(true, false, "Dish can only be changed or deleted by its owner or an editor.")]
    [InlineData(false, true, "Dish can only be changed or deleted by its owner or an administrator.")]
    [InlineData(false, false, "Element with Id={0} does not exist.")]
    public async Task Dish_Of_Someone_Else_Should_Not_Be_Changed(bool isPublic, bool isInMenu, string expected)
    {
        //Arrange
        var dish = NewDish("Soup", isPublic: isPublic);
        _menuRepoMock.AnyAsync(Arg.Any<Specification<Menu>>(), Arg.Any<CancellationToken>()).Returns(isInMenu);
        _dishRepoMock.GetByIdAsync(Arg.Is(dish.Id), Arg.Any<CancellationToken>()).Returns(dish);
        var updateDto = new DishUpdateDto { Id = dish.Id, Name = "Name", Description = "Description", ServingSize = 1 };

        //Act
        var sut = new DishService(Resources, _uowMock, new TestUser(Guid.NewGuid()));
        var updated = await sut.UpdateAsync(updateDto, CancellationToken.None);
        var deleted = await sut.DeleteAsync(dish.Id, CancellationToken.None);

        //Assert
        expected = string.Format(expected, dish.Id);
        Assert.Equal(expected, updated.Error);
        Assert.Equal(expected, deleted.Error);
        await _uowMock.DidNotReceiveWithAnyArgs().SaveAsync(default);
    }
}
