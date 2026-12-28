namespace PieceOfCake.Core.Common.Entities;

/// <summary>
/// Something that belongs to a user, or to nobody, such as the starting dishes.
/// </summary>
public interface IOwned
{
    Guid? OwnerId { get; }
}
