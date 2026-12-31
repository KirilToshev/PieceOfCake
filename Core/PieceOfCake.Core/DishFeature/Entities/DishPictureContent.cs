namespace PieceOfCake.Core.DishFeature.Entities;

/// <summary>
/// The two versions of a picture, both as JPEG: a large one, and a small one for lists.
/// </summary>
public class DishPictureContent
{
    protected DishPictureContent ()
    {
    }

    internal DishPictureContent (Guid pictureId, byte[] large, byte[] small) =>
        (Id, Large, Small) = (pictureId, large, small);

    /// <summary>
    /// The same as that of the <see cref="DishPicture"/>.
    /// </summary>
    public Guid Id { get; private set; }

    public byte[] Large { get; private set; } = [];

    public byte[] Small { get; private set; } = [];
}
