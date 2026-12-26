namespace PieceOfCake.Application.Common.Dtos;

public interface IOwnedDto
{
    /// <summary>
    /// Whether the user who asked may change and delete this item.
    /// </summary>
    bool CanChange { get; }
}
