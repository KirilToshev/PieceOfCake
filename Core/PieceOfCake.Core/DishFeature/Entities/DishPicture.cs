using PieceOfCake.Core.Common.Entities;

namespace PieceOfCake.Core.DishFeature.Entities;

/// <summary>
/// A picture that someone uploaded. It belongs to no dish until they save the dish with it.
/// </summary>
/// <remarks>
/// It never changes, so apps can keep it. Another picture gets another id.
/// </remarks>
public class DishPicture : GuidEntity
{
    protected DishPicture ()
    {
    }

    public DishPicture (Guid uploaderId, byte[] large, byte[] small, DateTimeOffset now)
    {
        UploaderId = uploaderId;
        UploadedAt = now;
        Size = large.Length + small.Length;
        Content = new DishPictureContent(Id, large, small);
    }

    /// <summary>
    /// Empty when they deleted their account. Not always the owner of the dish, because others can change it too.
    /// </summary>
    public Guid? UploaderId { get; private set; }

    public DateTimeOffset UploadedAt { get; private set; }

    /// <summary>
    /// In bytes, of both versions together.
    /// </summary>
    public int Size { get; private set; }

    public Guid? DishId { get; private set; }

    /// <summary>
    /// The place among the pictures of the dish. The first one is 0.
    /// </summary>
    public int Position { get; internal set; }

    /// <summary>
    /// Only there for a new picture. It is too big to load it with every dish.
    /// </summary>
    public DishPictureContent? Content { get; private set; }
}
