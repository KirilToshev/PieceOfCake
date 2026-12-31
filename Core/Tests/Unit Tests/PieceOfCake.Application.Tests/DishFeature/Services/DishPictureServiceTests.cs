using NSubstitute;
using PieceOfCake.Application.DishFeature.Services;
using PieceOfCake.Contracts.DishFeature;
using PieceOfCake.Core.Common.Persistence;
using PieceOfCake.Core.DishFeature.Entities;

namespace PieceOfCake.Application.Tests.DishFeature.Services;

public class DishPictureServiceTests : TestsBase
{
    private const long MaxTotal = 200 * 1024 * 1024;

    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly IPictureShrinker _shrinker = Substitute.For<IPictureShrinker>();

    private DishPictureService NewService () => new(Resources, _unitOfWork, CurrentUser, Substitute.For<IDishService>(), _shrinker);

    [Theory]
    [InlineData(MaxTotal - 3, true)]
    [InlineData(MaxTotal - 2, false)]
    public async Task Upload_Should_Stop_When_The_User_Has_No_Space_Left (long used, bool isAllowed)
    {
        _shrinker.Shrink(Arg.Any<byte[]>()).Returns(new ShrunkPicture([1, 2], [3]));
        _unitOfWork.DishPictureRepository.GetUploadedBytesAsync(CurrentUser.Id, Arg.Any<CancellationToken>()).Returns(used);

        var result = await NewService().UploadAsync(new() { Data = [1] }, CancellationToken.None);

        Assert.Equal(isAllowed, result.IsSuccess);
        if (!isAllowed)
            Assert.StartsWith("You have used all 200 MB for pictures.", result.Error);
        _unitOfWork.DishPictureRepository.Received(isAllowed ? 1 : 0).Insert(Arg.Any<DishPicture>());
        await _unitOfWork.Received(isAllowed ? 1 : 0).SaveAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Upload_Should_Refuse_A_Large_File_Before_Opening_It ()
    {
        var result = await NewService().UploadAsync(new() { Data = new byte[PictureLimits.MaxUploadBytes + 1] }, CancellationToken.None);

        Assert.Equal("A picture can't be larger than 2 MB.", result.Error);
        _shrinker.DidNotReceive().Shrink(Arg.Any<byte[]>());
    }

    /// <summary>
    /// The apps only know the first one.
    /// </summary>
    [Fact]
    public void Apps_Should_Have_The_Same_Limit_As_The_Dish () => Assert.Equal(PictureLimits.MaxPictures, Dish.MaxPictures);
}
