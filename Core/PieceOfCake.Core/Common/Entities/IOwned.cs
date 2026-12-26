namespace PieceOfCake.Core.Common.Entities;

/// <summary>
/// Something that belongs to a user. Without an owner, only administrators can change it.
/// </summary>
public interface IOwned
{
    Guid? OwnerId { get; }
}
