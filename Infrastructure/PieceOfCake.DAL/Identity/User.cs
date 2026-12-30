using CSharpFunctionalExtensions;
using Microsoft.AspNetCore.Identity;
using PieceOfCake.Core.Common;
using PieceOfCake.Core.Common.Resources;
using PieceOfCake.Core.Common.ValueObjects;

namespace PieceOfCake.DAL.Identity;

/// <summary>
/// An account, with its email address, password and settings. Core just knows the id of a user.
/// </summary>
public class User : IdentityUser<Guid>
{
    /// <summary>
    /// What others see instead of the email address. Empty when the user never chose one. More users can have the same name.
    /// </summary>
    public Name? DisplayName { get; private set; }

    public UserSettings Settings { get; set; } = new();

    /// <summary>
    /// Leaving out the name removes it.
    /// </summary>
    public Result SetDisplayName (string? displayName, IResources resources)
    {
        if (string.IsNullOrWhiteSpace(displayName))
        {
            DisplayName = null;
            return Result.Success();
        }

        // Others see the email address of someone without a name, so this could look like the address of another user.
        if (displayName.Contains('@'))
            return Result.Failure(resources.UserErrors.DisplayNameHasAtSign);

        return Name.Create(displayName.Trim(), resources, x => x.CommonTerms.Person, Constants.FIFTY)
            .Tap(name => DisplayName = name);
    }
}
