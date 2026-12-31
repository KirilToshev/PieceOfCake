using PieceOfCake.Core.DishFeature.Entities;

namespace PieceOfCake.Core.Common.Persistence;

/// <summary>
/// The only place that knows where the pictures are stored. The pictures it returns come without their content.
/// </summary>
public interface IDishPictureRepository : IGenericRepository<DishPicture>
{
    /// <param name="isSmall">The version for lists.</param>
    Task<byte[]?> GetContentAsync (Guid id, bool isSmall, CancellationToken cancellationToken);

    /// <summary>
    /// How much space the pictures of this user take, in bytes.
    /// </summary>
    Task<long> GetUploadedBytesAsync (Guid uploaderId, CancellationToken cancellationToken);

    /// <summary>
    /// Deletes the pictures without a dish, of all users. Doesn't wait for <see cref="IUnitOfWork.SaveAsync"/>.
    /// </summary>
    Task DeleteUnusedAsync (DateTimeOffset uploadedBefore, CancellationToken cancellationToken);
}
