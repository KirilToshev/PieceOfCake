using CSharpFunctionalExtensions;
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


    private static readonly DateTimeOffset _now = new(2026, 12, 31, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid _reviewerId = Guid.NewGuid();

    private Dish NewDish (Guid? ownerId)
    {
        var example = _dishFakes.Create();
        return Dish.Create(
            ownerId, "Soup", "Boil.", 2, example.MealOfTheDayTypes, example.Ingredients, Resources).Value;
    }

    private Dish NewWaitingDish (Guid? ownerId)
    {
        var dish = NewDish(ownerId);
        Assert.True(dish.SubmitForApproval(_now).IsSuccess);
        return dish;
    }

    private Task<Result> Approve (Dish dish) => dish.ApproveAsync(_reviewerId, _now.AddDays(1), Resources, _uowMock, CancellationToken.None);

    private async Task<Dish> NewPublicDish (Guid? ownerId)
    {
        var dish = NewWaitingDish(ownerId);
        Assert.True((await Approve(dish)).IsSuccess);
        return dish;
    }

    private Result Reject (Dish dish, string? reason = " Too much salt. ") => dish.Reject(_reviewerId, reason, _now.AddDays(2), Resources);

    private Result<Dish> Change (Dish dish, bool keepsReview) => dish.Update(
        "Better soup", dish.Description, dish.ServingSize, dish.MealOfTheDayTypes, dish.Ingredients, Resources, keepsReview);

    private static (DishState, Visibility, DateTimeOffset?) Progress (Dish dish) => (dish.DishState.State, dish.Visibility, dish.Review.RequestedAt);

    private static (Guid?, DateTimeOffset?, string?) Review (Dish dish) => (dish.Review.ReviewerId, dish.Review.ReviewedAt, dish.Review.RejectionReason);

    [Fact]
    public void Dish_Should_Wait_For_Approval_Until_The_Request_Is_Taken_Back ()
    {
        var dish = NewWaitingDish(Guid.NewGuid());
        Assert.Equal((DishState.AwaitingApproval, Visibility.Private, _now), Progress(dish));

        // Asking again doesn't move it to the end of the queue.
        Assert.True(dish.SubmitForApproval(_now.AddDays(1)).IsSuccess);
        Assert.Equal(_now, dish.Review.RequestedAt);

        Assert.True(dish.WithdrawFromApproval(Resources).IsSuccess);
        Assert.Equal((DishState.Draft, Visibility.Private, null), Progress(dish));
        Assert.StartsWith("This dish was changed or reviewed in the meantime.", dish.WithdrawFromApproval(Resources).Error);
    }

    [Fact]
    public async Task Approved_Dish_Should_Be_Public_And_Say_Who_Approved_It ()
    {
        var dish = await NewPublicDish(Guid.NewGuid());

        Assert.Equal((DishState.Active, Visibility.Public, null), Progress(dish));
        Assert.Equal((_reviewerId, _now.AddDays(1), null), Review(dish));
        // The first reviewer stays, when two of them decide.
        Assert.True((await Approve(dish)).IsFailure);
        // An approval can't be taken back like a request.
        Assert.True(dish.WithdrawFromApproval(Resources).IsFailure);
        Assert.Equal((DishState.Active, Visibility.Public, null), Progress(dish));

        dish.Review.RemoveReviewer();
        Assert.Equal((null, _now.AddDays(1), null), Review(dish));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Rejected_Dish_Should_Be_Private_And_Say_Why (bool wasPublic)
    {
        var dish = wasPublic ? await NewPublicDish(Guid.NewGuid()) : NewWaitingDish(Guid.NewGuid());

        Assert.True(Reject(dish).IsSuccess);

        Assert.Equal((DishState.Rejected, Visibility.Private, null), Progress(dish));
        Assert.Equal((_reviewerId, _now.AddDays(2), "Too much salt."), Review(dish));
        Assert.True((await Approve(dish)).IsFailure);
        // The owner has to change something first.
        Assert.Equal("Transition between state Rejected and state Awaiting Approval is invalid.", dish.SubmitForApproval(_now).Error);
    }

    [Fact]
    public void Rejecting_Should_Need_A_Reason_And_A_Request ()
    {
        var dish = NewWaitingDish(Guid.NewGuid());

        foreach (var reason in new[] { null, "", " " })
            Assert.StartsWith("Write why you reject this dish", Reject(dish, reason).Error);
        Assert.Equal("The reason can't be longer than 1000 characters.", Reject(dish, new string('a', 1001)).Error);
        Assert.Equal((DishState.AwaitingApproval, Visibility.Private, _now), Progress(dish));
        Assert.True(Reject(dish, new string('a', 1000)).IsSuccess);

        var draft = NewDish(Guid.NewGuid());
        Assert.True(Reject(draft).IsFailure);
        Assert.Equal((DishState.Draft, Visibility.Private, null), Progress(draft));
    }

    [Fact]
    public async Task Dish_Without_Owner_Should_Only_Be_Rejected_While_It_Waits ()
    {
        var dish = await NewPublicDish(null);

        Assert.False(dish.CanBeRejected);
        Assert.StartsWith("This dish has no owner who could improve it", Reject(dish).Error);
        Assert.Equal((DishState.Active, Visibility.Public, null), Progress(dish));

        // An administrator asked for this one.
        Assert.True(Reject(NewWaitingDish(null)).IsSuccess);
    }

    [Fact]
    public async Task Change_Should_End_The_Review_Unless_We_Trust_The_User ()
    {
        var rejected = NewWaitingDish(Guid.NewGuid());
        Reject(rejected);
        foreach (var (dish, keepsReview) in new[]
        {
            (NewWaitingDish(Guid.NewGuid()), false), (await NewPublicDish(Guid.NewGuid()), false), (rejected, false), (NewDish(Guid.NewGuid()), true)
        })
        {
            Assert.True(Change(dish, keepsReview).IsSuccess);
            Assert.Equal("Better soup", dish.Name.Value);
            Assert.Equal((DishState.Draft, Visibility.Private, null), Progress(dish));
            Assert.Equal((null, null, null), Review(dish));
        }

        var (waiting, approved) = (NewWaitingDish(Guid.NewGuid()), await NewPublicDish(Guid.NewGuid()));
        Assert.True(Change(waiting, keepsReview: true).IsSuccess);
        Assert.Equal((DishState.AwaitingApproval, Visibility.Private, _now), Progress(waiting));
        Assert.True(Change(approved, keepsReview: true).IsSuccess);
        Assert.Equal((DishState.Active, Visibility.Public, null), Progress(approved));
        Assert.Equal((_reviewerId, _now.AddDays(1), null), Review(approved));
    }

    [Fact]
    public async Task Refused_Change_Should_Keep_The_Approval ()
    {
        var dish = await NewPublicDish(Guid.NewGuid());

        Assert.True(dish.Update("", "Boil.", 2, dish.MealOfTheDayTypes, dish.Ingredients, Resources).IsFailure);

        Assert.Equal((DishState.Active, Visibility.Public, null), Progress(dish));
    }

    private static DishPicture NewPicture () => new(Guid.NewGuid(), [1, 2, 3], [4], _now);

    private Result<Dish> SetPictures (Dish dish, params DishPicture[] pictures) => dish.Update(
        dish.Name, dish.Description, dish.ServingSize, dish.MealOfTheDayTypes, dish.Ingredients, Resources, pictures: pictures);

    [Fact]
    public void Dish_Should_Have_Up_To_Five_Pictures_In_The_Chosen_Order ()
    {
        var dish = NewDish(Guid.NewGuid());
        Assert.Empty(dish.Pictures);
        var pictures = Enumerable.Range(0, 6).Select(_ => NewPicture()).ToArray();
        Assert.Equal(4, pictures[0].Size);

        Assert.True(SetPictures(dish, pictures[..5]).IsSuccess);
        Assert.Equal(pictures[..5], dish.Pictures);

        Assert.Equal("A dish can have up to 5 pictures.", SetPictures(dish, pictures).Error);
        Assert.Equal(pictures[..5], dish.Pictures);

        DishPicture[] others = [pictures[4], pictures[5], pictures[0]];
        Assert.True(SetPictures(dish, others).IsSuccess);
        Assert.Equal(others, dish.Pictures);

        // An app that doesn't know about pictures keeps them.
        Assert.True(Change(dish, keepsReview: false).IsSuccess);
        Assert.Equal(others, dish.Pictures);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Only_Another_Recipe_Or_A_New_Picture_Should_End_The_Review (bool isPublic)
    {
        var (first, second) = (NewPicture(), NewPicture());
        async Task<Dish> NewReviewedDish ()
        {
            var dish = NewDish(Guid.NewGuid());
            Assert.True(SetPictures(dish, first, second).IsSuccess);
            dish.SubmitForApproval(_now);
            if (isPublic)
                await Approve(dish);
            return dish;
        }

        var kept = await NewReviewedDish();
        var progress = Progress(kept);
        Assert.NotEqual(DishState.Draft, kept.DishState.State);
        // Nothing, another order, and one less. Also with the ingredients the other way around.
        foreach (var pictures in new DishPicture[][] { [first, second], [second, first], [second], [] })
        {
            Assert.True(kept.Update(
                kept.Name, kept.Description, kept.ServingSize, kept.MealOfTheDayTypes, kept.Ingredients.Reverse().ToList(), Resources, pictures: pictures).IsSuccess);
            Assert.Equal(progress, Progress(kept));
            Assert.Equal(pictures, kept.Pictures);
        }

        var changes = new Func<Dish, Result<Dish>>[]
        {
            x => SetPictures(x, first, second, NewPicture()),
            x => SetPictures(x, NewPicture()),
            x => x.Update("Soup 2", x.Description, x.ServingSize, x.MealOfTheDayTypes, x.Ingredients, Resources),
            x => x.Update("soup", x.Description, x.ServingSize, x.MealOfTheDayTypes, x.Ingredients, Resources),
            x => x.Update(x.Name, "Boil!", x.ServingSize, x.MealOfTheDayTypes, x.Ingredients, Resources),
            x => x.Update(x.Name, x.Description, 3, x.MealOfTheDayTypes, x.Ingredients, Resources),
            x => x.Update(x.Name, x.Description, x.ServingSize, [_mealOfTheDayTypeFakes.Create()], x.Ingredients, Resources),
            x => x.Update(x.Name, x.Description, x.ServingSize, x.MealOfTheDayTypes, x.Ingredients.Append(NewIngredient(1)).ToList(), Resources),
            x => x.Update(x.Name, x.Description, x.ServingSize, x.MealOfTheDayTypes, OtherQuantities(x), Resources)
        };
        foreach (var change in changes)
        {
            var dish = await NewReviewedDish();
            Assert.True(change(dish).IsSuccess);
            Assert.Equal((DishState.Draft, Visibility.Private, null), Progress(dish));
        }
    }

    private Ingredient NewIngredient (float quantity) =>
        Ingredient.Create(quantity, _ingredientFakes.One_Number_Of_Carrots.MeasureUnit, GetRequiredService<IProductFakes>().Create(), Resources).Value;

    private List<Ingredient> OtherQuantities (Dish dish) =>
        [.. dish.Ingredients.Select(x => Ingredient.Create(x.Quantity + 1, x.MeasureUnit, x.Product, Resources).Value)];

    [Fact]
    public void Rejected_Dish_Should_Become_A_Draft_With_Any_Change ()
    {
        var picture = NewPicture();
        var dish = NewDish(Guid.NewGuid());
        SetPictures(dish, picture);
        dish.SubmitForApproval(_now);
        Assert.True(Reject(dish, "The picture shows another dish.").IsSuccess);

        Assert.True(SetPictures(dish).IsSuccess);

        Assert.Equal((DishState.Draft, Visibility.Private, null), Progress(dish));
        Assert.True(dish.SubmitForApproval(_now).IsSuccess);
    }
}
