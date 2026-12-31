using CSharpFunctionalExtensions;
using Microsoft.EntityFrameworkCore;
using PieceOfCake.Application.DishFeature.Services;
using PieceOfCake.Contracts.DishFeature;
using PieceOfCake.Contracts.IngredientFeature;
using PieceOfCake.Core.DishFeature.Entities;

namespace PieceOfCake.DAL.Tests;

public class DishPictureTests(SqlServerFixture sqlServer) : DatabaseTests(sqlServer)
{
    private static readonly CancellationToken None = CancellationToken.None;

    /// <summary>
    /// The real one is tested with the Web API.
    /// </summary>
    private class FakeShrinker : IPictureShrinker
    {
        public Result<ShrunkPicture> Shrink (byte[] data) => new ShrunkPicture(data, [data[0]]);
    }

    private DishService NewDishService () => new(Resources, NewUnitOfWork(), CurrentUser);

    private async Task<Guid> Upload (byte first)
    {
        using var unitOfWork = NewUnitOfWork();
        using var dishes = NewDishService();
        var service = new DishPictureService(Resources, unitOfWork, CurrentUser, dishes, new FakeShrinker());
        return (await service.UploadAsync(new() { Data = [first, 0, 0] }, None)).Value.Id;
    }

    private async Task<DishUpdateDto> NewDish (Guid id = default, params Guid[] pictures)
    {
        using var unitOfWork = NewUnitOfWork();
        return new DishUpdateDto
        {
            Id = id, Name = "Soup", Description = "Description", ServingSize = 2,
            MealOfTheDayTypeIds = [(await unitOfWork.MealOfTheDayTypeRepository.GetAsync(None)).First().Id],
            IngredientsDtos =
            [
                new IngredientCreateDto
                {
                    Quantity = 1, ProductName = "Tahini", MeasureUnitId = (await unitOfWork.MeasureUnitRepository.GetAsync(None)).First().Id
                }
            ],
            PictureIds = pictures
        };
    }

    private async Task<IEnumerable<Guid>> ReadPictures (Guid dishId)
    {
        using var unitOfWork = NewUnitOfWork();
        var dish = (await unitOfWork.DishRepository.GetByIdAsync(dishId, None))!;
        // Too big to load it with every dish.
        Assert.All(dish.Pictures, x => Assert.Null(x.Content));
        return dish.Pictures.Select(x => x.Id);
    }

    private async Task<IEnumerable<Guid>> ReadStoredContents ()
    {
        await using var context = NewContext();
        return await context.Set<DishPictureContent>().Select(x => x.Id).ToListAsync();
    }

    [Fact]
    public async Task Pictures_Should_Be_Stored_In_Order_And_Deleted_With_Their_Dish ()
    {
        var (first, second, third) = (await Upload(1), await Upload(2), await Upload(3));
        Guid id;
        using (var service = NewDishService())
            id = (await service.CreateAsync(await NewDish(default, second, first), None)).Value.Id;
        Assert.Equal([second, first], await ReadPictures(id));

        using (var unitOfWork = NewUnitOfWork())
        {
            Assert.Equal([1, 0, 0], await unitOfWork.DishPictureRepository.GetContentAsync(first, isSmall: false, None));
            Assert.Equal([1], await unitOfWork.DishPictureRepository.GetContentAsync(first, isSmall: true, None));
            Assert.Null(await unitOfWork.DishPictureRepository.GetContentAsync(Guid.NewGuid(), isSmall: true, None));
            Assert.Equal(3 * 4, await unitOfWork.DishPictureRepository.GetUploadedBytesAsync(CurrentUser.Id, None));
            Assert.Equal(0, await unitOfWork.DishPictureRepository.GetUploadedBytesAsync(Guid.NewGuid(), None));
        }

        // A picture that is taken out is gone at once, so it makes room for others.
        using (var service = NewDishService())
            Assert.Equal([first, third], (await service.UpdateAsync(await NewDish(id, first, third), None)).Value.PictureIds);
        Assert.Equal([first, third], await ReadPictures(id));
        Assert.Equal(new[] { first, third }.Order(), (await ReadStoredContents()).Order());

        using (var service = NewDishService())
        {
            Assert.StartsWith("One of the pictures is no longer there.", (await service.UpdateAsync(await NewDish(id, second), None)).Error);
            Assert.True((await service.DeleteAsync(id, None)).IsSuccess);
        }
        Assert.Empty(await ReadStoredContents());
    }

    [Fact]
    public async Task Upload_Should_Delete_Unused_Pictures_After_A_Day ()
    {
        var (used, old, recent) = (await Upload(1), await Upload(2), await Upload(3));
        using (var service = NewDishService())
            Assert.True((await service.CreateAsync(await NewDish(default, used), None)).IsSuccess);
        await using (var context = NewContext())
            foreach (var (id, hours) in new[] { (used, 25), (old, 25), (recent, 23) })
                await context.DishPictures.Where(x => x.Id == id)
                    .ExecuteUpdateAsync(x => x.SetProperty(picture => picture.UploadedAt, DateTimeOffset.UtcNow.AddHours(-hours)));

        var latest = await Upload(4);

        Assert.Equal(new[] { used, recent, latest }.Order(), (await ReadStoredContents()).Order());
    }
}
