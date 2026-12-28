using System.Net;
using Microsoft.Extensions.Localization;
using PieceOfCake.Client.Api;
using PieceOfCake.Client.Texts;

namespace PieceOfCake.Client.Dishes;

internal static class DishErrors
{
    /// <summary>
    /// For a missing dish, the text of the API is about ids, which people don't know.
    /// </summary>
    public static string ExplainDishError(this IStringLocalizer<AppTexts> texts, ApiError error) =>
        error.Status == HttpStatusCode.NotFound ? texts["DishNotFound"] : error.Text;
}
