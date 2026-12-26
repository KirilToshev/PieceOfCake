using Microsoft.AspNetCore.Identity;

namespace PieceOfCake.WebApi.Accounts;

public static class IdentityResultExtensions
{
    /// <summary>
    /// All errors in one text, for the answer to the user.
    /// </summary>
    public static string ErrorText (this IdentityResult result) => string.Join(" ", result.Errors.Select(x => x.Description));
}
