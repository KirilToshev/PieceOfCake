namespace PieceOfCake.Contracts.Common;

public interface IOwnedDto
{
    /// <summary>
    /// Whether the user who asked may change and delete this item.
    /// </summary>
    bool CanChange { get; }
}
