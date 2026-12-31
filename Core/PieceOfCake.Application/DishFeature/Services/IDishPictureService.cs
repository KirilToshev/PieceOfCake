using CSharpFunctionalExtensions;
using PieceOfCake.Contracts.DishFeature;

namespace PieceOfCake.Application.DishFeature.Services;

public interface IDishPictureService
{
    /// <summary>
    /// Stores a picture of the user. It only gets to a dish when they save the dish with it.
    /// </summary>
    Task<Result<DishPictureDto>> UploadAsync (DishPictureCreateDto createDto, CancellationToken cancellationToken);

    /// <summary>
    /// The picture as JPEG, for everyone who can open its dish. Before it has one, only for the user who uploaded it.
    /// </summary>
    /// <param name="isSmall">The version for lists.</param>
    Task<Result<byte[]>> GetAsync (Guid id, bool isSmall, CancellationToken cancellationToken);
}
