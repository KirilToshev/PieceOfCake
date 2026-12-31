using PieceOfCake.Contracts.AccountFeature;
using PieceOfCake.Contracts.Common;

namespace PieceOfCake.Contracts.MenuFeature;

/// <summary>
/// What people need to recognize a menu: who made it, for when, and its name. The apps make one text of it,
/// because how a date looks depends on the language.
/// </summary>
public record MenuTitleDto : IdDto<Guid>
{
    /// <summary>
    /// Empty for menus from before there were accounts.
    /// </summary>
    public required UserNameDto? Owner { get; init; }

    public required DateOnly StartDate { get; init; }
    public required DateOnly EndDate { get; init; }
    public required string? Name { get; init; }
}
