using NSubstitute;
using PieceOfCake.Core.Common;
using PieceOfCake.Core.Common.Enumerations;
using PieceOfCake.Core.Common.Persistence;
using PieceOfCake.Core.Common.Specifications;
using PieceOfCake.Core.DishFeature.Entities;
using PieceOfCake.Core.DishFeature.Enumerations;
using PieceOfCake.Core.IngredientFeature.Entities;
using PieceOfCake.Core.IngredientFeature.ValueObjects;
using PieceOfCake.Tests.Common;
using PieceOfCake.Tests.Common.Fakes.Interfaces;

namespace PieceOfCake.Core.Tests.DishFeature.Entities;
public class DishTests : TestsBase
{
    private IDishFakes _dishFakes;
    private IMealOfTheDayTypeFakes _mealOfTheDayTypeFakes;
    private IIngredientFakes _ingredientFakes;
    private readonly IUnitOfWork _uowMock;
    private readonly IMealOfTheDayTypeRepository _mealTypeRepoMock;
    private readonly IMeasureUnitRepository _measureUnitRepoMock;
    private readonly IProductRepository _productRepoMock;

    public DishTests ()
    {
        _uowMock = Substitute.For<IUnitOfWork>();
        _mealTypeRepoMock = Substitute.For<IMealOfTheDayTypeRepository>();
        _measureUnitRepoMock = Substitute.For<IMeasureUnitRepository>();
        _productRepoMock = Substitute.For<IProductRepository>();

        _dishFakes = GetRequiredService<IDishFakes>();
        _mealOfTheDayTypeFakes = GetRequiredService<IMealOfTheDayTypeFakes>();
        _ingredientFakes = GetRequiredService<IIngredientFakes>();

        _mealTypeRepoMock.FirstOrDefaultAsync(Arg.Any<Specification<MealOfTheDayType>>(), Arg.Any<CancellationToken>())
            .Returns(null as MealOfTheDayType);
        _measureUnitRepoMock.FirstOrDefaultAsync(Arg.Any<Specification<MeasureUnit>>(), Arg.Any<CancellationToken>())
            .Returns(null as MeasureUnit);
        _productRepoMock.FirstOrDefaultAsync(Arg.Any<Specification<Product>>(), Arg.Any<CancellationToken>())
            .Returns(null as Product);
        _uowMock.MealOfTheDayTypeRepository.Returns(_mealTypeRepoMock);
        _uowMock.MeasureUnitRepository.Returns(_measureUnitRepoMock);
        _uowMock.ProductRepository.Returns(_productRepoMock);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData(null)]
    public void Create_Should_Return_User_Error_If_Created_Without_Name (string? name)
    {
        var validDish = _dishFakes.Create();

        var dishResult = Dish.Create(
            Guid.NewGuid(),
            name: name, 
            description: validDish.Description,
            servingSize: validDish.ServingSize,
            mealOfTheDayTypes: validDish.MealOfTheDayTypes,
            ingredients: validDish.Ingredients,
            Resources);

        Assert.True(dishResult.IsFailure);
        Assert.Equal($"{Resources.CommonTerms.Dish} must have a name.", dishResult.Error);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData(null)]
    public void Create_Should_Return_User_Error_If_Description_Is_Invalid (string? description)
    {
        var validDish = _dishFakes.Create();

        var dishResult = Dish.Create(
            Guid.NewGuid(),
            name: validDish.Name,
            description: description,
            servingSize: validDish.ServingSize,
            mealOfTheDayTypes: validDish.MealOfTheDayTypes,
            ingredients: validDish.Ingredients,
            Resources);

        Assert.True(dishResult.IsFailure);
        Assert.Equal($"{Resources.CommonTerms.Dish} must have a description.", dishResult.Error);
    }

    [Fact]
    public void Create_Should_Return_User_Error_If_Description_Exceeds_Symbols_Count_Limit ()
    {
        var validDish = _dishFakes.Create();

        var dishResult = Dish.Create(
            Guid.NewGuid(),
            name: validDish.Name,
            description: Fixture.CreateStringOfLength(Constants.TEN_THOUSAND + 1),
            servingSize: validDish.ServingSize,
            mealOfTheDayTypes: validDish.MealOfTheDayTypes,
            ingredients: validDish.Ingredients,
            Resources);

        Assert.True(dishResult.IsFailure);
        Assert.Equal($"{Resources.CommonTerms.Dish} description can't be longer than {Constants.TEN_THOUSAND} characters.", dishResult.Error);
    }

    [Fact]
    public void Create_Should_Return_User_Error_If_Number_Of_Servings_Is_Less_Than_One ()
    {
        var validDish = _dishFakes.Create();

        var dishResult = Dish.Create(
            Guid.NewGuid(),
            name: validDish.Name,
            description: validDish.Description,
            servingSize: 0,
            mealOfTheDayTypes: validDish.MealOfTheDayTypes,
            ingredients: validDish.Ingredients,
            Resources);

        Assert.True(dishResult.IsFailure);
        Assert.Equal($"A dish must have at least one serving.", dishResult.Error);
    }

    [Fact]
    public void Create_Should_Return_User_Error_If_Number_Of_Servings_Is_GreatOrEqual_To_255()
    {
        var validDish = _dishFakes.Create();

        var dishResult = Dish.Create(
            Guid.NewGuid(),
            name: validDish.Name,
            description: validDish.Description,
            servingSize: byte.MaxValue,
            mealOfTheDayTypes: validDish.MealOfTheDayTypes,
            ingredients: validDish.Ingredients,
            Resources);

        Assert.True(dishResult.IsFailure);
        Assert.Equal($"A dish can't have more than {byte.MaxValue - 1} servings.", dishResult.Error);
    }

    [Fact]
    public void Create_Should_Return_User_Error_If_MealOfTheDayTypes_Is_Empty ()
    {
        var validDish = _dishFakes.Create();

        var dishResult = Dish.Create(
            Guid.NewGuid(),
            name: validDish.Name,
            description: validDish.Description,
            servingSize: validDish.ServingSize,
            mealOfTheDayTypes: new MealOfTheDayType[] { },
            ingredients: validDish.Ingredients,
            Resources);

        Assert.True(dishResult.IsFailure);
        Assert.Equal("Choose at least one meal, such as breakfast or lunch.", dishResult.Error);
    }

    [Fact]
    public void Create_Should_Return_User_Error_If_MealOfTheDayTypes_Contains_Not_Unique_Values ()
    {
        var validDish = _dishFakes.Create();

        var dishResult = Dish.Create(
            Guid.NewGuid(),
            name: validDish.Name,
            description: validDish.Description,
            servingSize: validDish.ServingSize,
            mealOfTheDayTypes:
            [
                _mealOfTheDayTypeFakes.Breakfast,
                _mealOfTheDayTypeFakes.Breakfast
            ],
            ingredients: validDish.Ingredients,
            Resources);

        Assert.True(dishResult.IsFailure);
        Assert.Equal($"Each meal can only be chosen once.", dishResult.Error);
    }

    [Fact]
    public void Create_Should_Return_User_Error_If_Ingredients_Is_Empty ()
    {
        var validDish = _dishFakes.Create();

        var dishResult = Dish.Create(
            Guid.NewGuid(),
            name: validDish.Name,
            description: validDish.Description,
            servingSize: validDish.ServingSize,
            mealOfTheDayTypes: validDish.MealOfTheDayTypes,
            ingredients: [],
            Resources);

        Assert.True(dishResult.IsFailure);
        Assert.Equal("Add at least one ingredient.", dishResult.Error);
    }

    [Fact]
    public void Create_Should_Return_User_Error_If_Ingredients_Contains_Not_Unique_Products ()
    {
        var validDish = _dishFakes.Create();

        var dishResult = Dish.Create(
            Guid.NewGuid(),
            name: validDish.Name,
            description: validDish.Description,
            servingSize: validDish.ServingSize,
            mealOfTheDayTypes: validDish.MealOfTheDayTypes,
            ingredients: new Ingredient[] 
            {
                _ingredientFakes.One_Number_Of_Carrots,
                _ingredientFakes.One_Number_Of_Carrots
            },
            Resources);

        Assert.True(dishResult.IsFailure);
        Assert.Equal("Each product can only be in the ingredients once.", dishResult.Error);
    }

    [Fact]
    public void Create_Should_Succseed_If_Data_Is_Valid ()
    {
        var validDish = _dishFakes.Create();

        var dishResult = Dish.Create(
            Guid.NewGuid(),
            name: validDish.Name,
            description: validDish.Description,
            servingSize: validDish.ServingSize,
            mealOfTheDayTypes: validDish.MealOfTheDayTypes,
            ingredients: validDish.Ingredients,
            Resources);
        var dish = dishResult.Value;

        Assert.True(dishResult.IsSuccess);
        Assert.Equal(validDish.Name, dish.Name);
        Assert.Equal(validDish.Description, dish.Description);
        Assert.Equal(validDish.ServingSize, dish.ServingSize);
        Assert.Equal(validDish.MealOfTheDayTypes, dish.MealOfTheDayTypes);
        Assert.Equal(validDish.Ingredients, dish.Ingredients);
        Assert.Equal(DishState.Draft, dish.DishState.State);
        Assert.Equal(Visibility.Private, dish.Visibility);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData(null)]
    public void Update_Should_Return_User_Error_If_Created_Without_Name (string? name)
    {
        var validDish = _dishFakes.Create();

        var dishResult = validDish.Update(
            name: name,
            description: validDish.Description,
            servingSize: validDish.ServingSize,
            mealOfTheDayTypes: validDish.MealOfTheDayTypes,
            ingredients: validDish.Ingredients,
            Resources);

        Assert.True(dishResult.IsFailure);
        Assert.Equal($"{Resources.CommonTerms.Dish} must have a name.", dishResult.Error);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData(null)]
    public void Update_Should_Return_User_Error_If_Description_Is_Invalid (string? description)
    {
        var validDish = _dishFakes.Create();

        var dishResult = validDish.Update(
            name: validDish.Name,
            description: description,
            servingSize: validDish.ServingSize,
            mealOfTheDayTypes: validDish.MealOfTheDayTypes,
            ingredients: validDish.Ingredients,
            Resources);

        Assert.True(dishResult.IsFailure);
        Assert.Equal($"{Resources.CommonTerms.Dish} must have a description.", dishResult.Error);
    }

    [Fact]
    public void Update_Should_Return_User_Error_If_Description_Exceeds_Symbols_Count_Limit ()
    {
        var validDish = _dishFakes.Create();

        var dishResult = validDish.Update(
            name: validDish.Name,
            description: Fixture.CreateStringOfLength(Constants.TEN_THOUSAND + 1),
            servingSize: validDish.ServingSize,
            mealOfTheDayTypes: validDish.MealOfTheDayTypes,
            ingredients: validDish.Ingredients,
            Resources);

        Assert.True(dishResult.IsFailure);
        Assert.Equal($"{Resources.CommonTerms.Dish} description can't be longer than {Constants.TEN_THOUSAND} characters.", dishResult.Error);
    }

    [Fact]
    public void Update_Should_Return_User_Error_If_Number_Of_Servings_Is_Less_Than_One ()
    {
        var validDish = _dishFakes.Create();

        var dishResult = validDish.Update(
            name: validDish.Name,
            description: validDish.Description,
            servingSize: 0,
            mealOfTheDayTypes: validDish.MealOfTheDayTypes,
            ingredients: validDish.Ingredients,
            Resources);

        Assert.True(dishResult.IsFailure);
        Assert.Equal($"A dish must have at least one serving.", dishResult.Error);
    }

    [Fact]
    public void Update_Should_Return_User_Error_If_MealOfTheDayTypes_Is_Empty ()
    {
        var validDish = _dishFakes.Create();

        var dishResult = validDish.Update(
            name: validDish.Name,
            description: validDish.Description,
            servingSize: validDish.ServingSize,
            mealOfTheDayTypes: new MealOfTheDayType[] { },
            ingredients: validDish.Ingredients,
            Resources);

        Assert.True(dishResult.IsFailure);
        Assert.Equal("Choose at least one meal, such as breakfast or lunch.", dishResult.Error);
    }

    [Fact]
    public void Update_Should_Return_User_Error_If_MealOfTheDayTypes_Contains_Not_Unique_Values ()
    {
        var validDish = _dishFakes.Create();

        var dishResult = validDish.Update(
            name: validDish.Name,
            description: validDish.Description,
            servingSize: validDish.ServingSize,
            mealOfTheDayTypes: new MealOfTheDayType[]
            {
                _mealOfTheDayTypeFakes.Breakfast,
                _mealOfTheDayTypeFakes.Breakfast
            },
            ingredients: validDish.Ingredients,
            Resources);

        Assert.True(dishResult.IsFailure);
        Assert.Equal($"Each meal can only be chosen once.", dishResult.Error);
    }

    [Fact]
    public void Update_Should_Return_User_Error_If_Ingredients_Is_Empty ()
    {
        var validDish = _dishFakes.Create();

        var dishResult = validDish.Update(
            name: validDish.Name,
            description: validDish.Description,
            servingSize: validDish.ServingSize,
            mealOfTheDayTypes: validDish.MealOfTheDayTypes,
            ingredients: new Ingredient[] { },
            Resources);

        Assert.True(dishResult.IsFailure);
        Assert.Equal("Add at least one ingredient.", dishResult.Error);
    }

    [Fact]
    public void Update_Should_Return_User_Error_If_Ingredients_Contains_Not_Unique_Products ()
    {
        var validDish = _dishFakes.Create();

        var dishResult = validDish.Update(
            name: validDish.Name,
            description: validDish.Description,
            servingSize: validDish.ServingSize,
            mealOfTheDayTypes: validDish.MealOfTheDayTypes,
            ingredients: new Ingredient[]
            {
                _ingredientFakes.One_Number_Of_Carrots,
                _ingredientFakes.One_Number_Of_Carrots
            },
            Resources);

        Assert.True(dishResult.IsFailure);
        Assert.Equal("Each product can only be in the ingredients once.", dishResult.Error);
    }

    [Fact]
    public void Update_Should_Succseed_If_Data_Is_Valid ()
    {
        var validDish = _dishFakes.Create();
        var expectedDish = _dishFakes.Create();

        var dishResult = validDish.Update(
            name: expectedDish.Name,
            description: expectedDish.Description,
            servingSize: expectedDish.ServingSize,
            mealOfTheDayTypes: expectedDish.MealOfTheDayTypes,
            ingredients: expectedDish.Ingredients,
            Resources);
        var dish = dishResult.Value;

        Assert.True(dishResult.IsSuccess);
        Assert.Equal(expectedDish.Name, dish.Name);
        Assert.Equal(expectedDish.Description, dish.Description);
        Assert.Equal(expectedDish.ServingSize, dish.ServingSize);
        Assert.Equal(expectedDish.MealOfTheDayTypes, dish.MealOfTheDayTypes);
        Assert.Equal(expectedDish.Ingredients, dish.Ingredients);
        Assert.Equal(DishState.Draft, dish.DishState.State);
    }


    [Fact]
    public void SubmitForApproval_Should_Change_Dish_State ()
    {
        var dish = _dishFakes.Create();

        var dishResult = dish.SubmitForApproval();

        Assert.True(dishResult.IsSuccess);
        Assert.Equal(DishState.AwaitingApproval, dish.DishState.State);
        Assert.Equal(Visibility.Private, dish.Visibility);
    }

    [Fact]
    public async Task Approve_Should_Change_Dish_State ()
    {
        var dish = _dishFakes.Create();
        dish.SubmitForApproval();

        var dishResult = await dish.ApproveAsync(Resources, _uowMock, CancellationToken.None);

        Assert.True(dishResult.IsSuccess);
        Assert.Equal(DishState.Active, dish.DishState.State);
        Assert.Equal(Visibility.Public, dish.Visibility);
    }

    [Fact]
    public void Reject_Should_Change_Dish_State ()
    {
        var dish = _dishFakes.Create();
        dish.SubmitForApproval();

        var dishResult = dish.Reject();

        Assert.True(dishResult.IsSuccess);
        Assert.Equal(DishState.Rejected, dish.DishState.State);
        Assert.Equal(Visibility.Private, dish.Visibility);
    }
}
