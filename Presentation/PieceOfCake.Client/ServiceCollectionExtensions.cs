using Microsoft.Extensions.DependencyInjection;
using PieceOfCake.Client.Accounts;
using PieceOfCake.Client.Api;
using PieceOfCake.Client.Dishes;
using PieceOfCake.Client.Menus;
using PieceOfCake.Client.NamedItems;
using PieceOfCake.Client.Users;

namespace PieceOfCake.Client;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers what both apps share. Each app adds its own <see cref="HttpClient"/>, <see cref="ILoginMethod"/>
    /// and <see cref="ILanguageSwitcher"/>.
    /// </summary>
    public static IServiceCollection AddClient(this IServiceCollection services) => services
        .AddLocalization()
        .AddSingleton<ApiClient>()
        .AddSingleton<Session>()
        .AddTransient<LanguageViewModel>()
        .AddTransient<LoginViewModel>()
        .AddTransient<RegisterViewModel>()
        .AddTransient<ForgotPasswordViewModel>()
        .AddTransient<DisplayNameViewModel>()
        .AddTransient<ChangePasswordViewModel>()
        .AddTransient<DeleteAccountViewModel>()
        .AddTransient<DishListViewModel>()
        .AddTransient<DishViewModel>()
        .AddTransient<DishFormViewModel>()
        .AddTransient<ReviewListViewModel>()
        .AddTransient<TodayViewModel>()
        .AddTransient<MenuListViewModel>()
        .AddTransient<MenuViewModel>()
        .AddTransient<MenuFormViewModel>()
        .AddTransient<InvitationViewModel>()
        .AddTransient<ProductListViewModel>()
        .AddTransient<MealTypeListViewModel>()
        .AddTransient<MeasureUnitListViewModel>()
        .AddTransient<UserListViewModel>();
}
