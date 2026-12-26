using CSharpFunctionalExtensions;
using PieceOfCake.Core.Common;
using PieceOfCake.Core.Common.Resources;
using PieceOfCake.Core.Common.ValueObjects;

namespace PieceOfCake.Core.MenuFeature.ValueObjects;

/// <summary>
/// Someone who eats from a menu: a user, or only a name for someone without an account.
/// </summary>
public record MenuPerson
{
    private MenuPerson ()
    {
    }

    /// <summary>
    /// Says which dish of each meal is theirs: place 1 has the first one. The menu gives everyone a place.
    /// </summary>
    public ushort Place { get; internal init; }

    public Guid? UserId { get; private init; }

    public Name? Name { get; private init; }

    /// <summary>
    /// Who this is, whatever their place. Capitals in a name don't matter.
    /// </summary>
    internal (Guid?, string?) Identity => (UserId, Name?.Value.ToUpperInvariant());

    public static MenuPerson ForUser (Guid userId) => new() { UserId = userId };

    /// <summary>
    /// Needs either a user or a name.
    /// </summary>
    public static Result<MenuPerson> Create (Guid? userId, string? name, IResources resources)
    {
        if (userId is null == name is null)
            return Result.Failure<MenuPerson>(resources.GenereteSentence(x => x.UserErrors.MenuPersonNeedsUserOrName));

        return userId is { } id
            ? ForUser(id)
            : Name.Create(name!.Trim(), resources, x => x.CommonTerms.Person, Constants.FIFTY)
                .Map(validName => new MenuPerson { Name = validName });
    }
}
