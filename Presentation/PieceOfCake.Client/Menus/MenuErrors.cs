using System.Net;
using Microsoft.Extensions.Localization;
using PieceOfCake.Client.Api;
using PieceOfCake.Client.Texts;

namespace PieceOfCake.Client.Menus;

internal static class MenuErrors
{
    /// <summary>
    /// For a missing menu, the text of the API is about ids, which people don't know.
    /// </summary>
    public static string ExplainMenuError(this IStringLocalizer<AppTexts> texts, ApiError error) =>
        error.Status == HttpStatusCode.NotFound ? texts["MenuNotFound"] : error.Text;
}
