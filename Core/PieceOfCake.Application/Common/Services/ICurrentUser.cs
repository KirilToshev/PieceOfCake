using PieceOfCake.Core.Common.Entities;

namespace PieceOfCake.Application.Common.Services;

/// <summary>
/// The user who is calling. The Web API reads this from the login.
/// </summary>
public interface ICurrentUser
{
    Guid Id { get; }

    bool IsAdmin { get; }

    bool CanChange (IOwned item) => IsAdmin || item.OwnerId == Id;
}
