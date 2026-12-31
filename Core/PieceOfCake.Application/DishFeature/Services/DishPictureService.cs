using CSharpFunctionalExtensions;
using PieceOfCake.Application.Common.Services;
using PieceOfCake.Contracts.DishFeature;
using PieceOfCake.Core.Common.Persistence;
using PieceOfCake.Core.Common.Resources;
using PieceOfCake.Core.Common.Specifications;
using PieceOfCake.Core.DishFeature.Entities;
using PieceOfCake.Core.DishFeature.Specifications;

namespace PieceOfCake.Application.DishFeature.Services;

public class DishPictureService(
    IResources resources, IUnitOfWork unitOfWork, ICurrentUser currentUser, IDishService dishService, IPictureShrinker shrinker)
    : IDishPictureService
{
    /// <summary>
    /// For one user, about 75 dishes with 5 pictures. When the database is full, nobody can save anything.
    /// </summary>
    public const int MaxTotalMegabytes = 200;

    private static readonly TimeSpan _keepUnused = TimeSpan.FromDays(1);

    public async Task<Result<DishPictureDto>> UploadAsync (DishPictureCreateDto createDto, CancellationToken cancellationToken)
    {
        if (createDto.Data.Length > PictureLimits.MaxUploadBytes)
            return Result.Failure<DishPictureDto>(resources.GenereteSentence(
                x => x.UserErrors.PictureIsTooLarge, x => $"{PictureLimits.MaxUploadMegabytes}"));

        var now = DateTimeOffset.UtcNow;
        // Here, because the app sleeps when nobody uses it. So nothing in it can run at a fixed time.
        await unitOfWork.DishPictureRepository.DeleteUnusedAsync(now - _keepUnused, cancellationToken);

        return await shrinker.Shrink(createDto.Data)
            .Map(shrunk => new DishPicture(currentUser.Id, shrunk.Large, shrunk.Small, now))
            .Ensure(
                async picture => picture.Size + await unitOfWork.DishPictureRepository.GetUploadedBytesAsync(currentUser.Id, cancellationToken)
                    <= MaxTotalMegabytes * 1024L * 1024,
                resources.GenereteSentence(x => x.UserErrors.PictureSpaceIsFull, x => $"{MaxTotalMegabytes}"))
            .Map(async picture =>
            {
                unitOfWork.DishPictureRepository.Insert(picture);
                await unitOfWork.SaveAsync(cancellationToken);
                return new DishPictureDto { Id = picture.Id };
            });
    }

    public async Task<Result<byte[]>> GetAsync (Guid id, bool isSmall, CancellationToken cancellationToken)
    {
        var picture = await unitOfWork.DishPictureRepository.GetByIdAsync(id, cancellationToken);
        if (picture is null || !await CanSeeAsync(picture, cancellationToken))
            return NotFound(id);

        // Someone can delete it in the meantime.
        return await unitOfWork.DishPictureRepository.GetContentAsync(id, isSmall, cancellationToken) is { } content
            ? content
            : NotFound(id);
    }

    private Result<byte[]> NotFound (Guid id) =>
        Result.Failure<byte[]>(resources.GenereteSentence(x => x.UserErrors.IdNotFound, x => $"{id}"));

    private async Task<bool> CanSeeAsync (DishPicture picture, CancellationToken cancellationToken)
    {
        if (picture.DishId is not { } dishId)
            return picture.UploaderId == currentUser.Id;

        // A list asks for many pictures at once, almost always of these dishes. This doesn't load them.
        return await unitOfWork.DishRepository.AnyAsync(
                new ByIdsSpecification<Dish>([dishId]).And(
                    new DishIsPublicSpecification().Or(new DishOwnedBySpecification(currentUser.Id))),
                cancellationToken)
            || (await dishService.GetByIdAsync(dishId, cancellationToken)).IsSuccess;
    }
}
