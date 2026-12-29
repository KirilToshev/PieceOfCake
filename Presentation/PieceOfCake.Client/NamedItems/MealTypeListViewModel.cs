using Microsoft.Extensions.Localization;
using PieceOfCake.Client.Accounts;
using PieceOfCake.Client.Api;
using PieceOfCake.Client.Texts;

namespace PieceOfCake.Client.NamedItems;

public class MealTypeListViewModel(ApiClient api, Session session, IStringLocalizer<AppTexts> texts)
    : NamedItemListViewModel(api, session, texts, "api/meal-of-the-day-types", hasOrder: true);
