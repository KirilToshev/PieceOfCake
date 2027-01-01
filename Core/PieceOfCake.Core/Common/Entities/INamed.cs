using PieceOfCake.Core.Common.ValueObjects;

namespace PieceOfCake.Core.Common.Entities;

/// <summary>
/// Something that is shown in lists by its name.
/// </summary>
public interface INamed
{
    Name Name { get; }
}
