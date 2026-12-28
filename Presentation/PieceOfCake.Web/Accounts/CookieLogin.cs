using CSharpFunctionalExtensions;
using PieceOfCake.Client.Accounts;
using PieceOfCake.Client.Api;
using PieceOfCake.Contracts.AccountFeature;

namespace PieceOfCake.Web.Accounts;

/// <summary>
/// The browser keeps the login in a cookie that code in the page can't read, so a malicious script can't steal it.
/// </summary>
public class CookieLogin(ApiClient api) : ILoginMethod
{
    public Task<UnitResult<ApiError>> SignInAsync(CredentialsDto credentials) => api.PostAsync("api/account/login?useCookies=true", credentials);

    public Task<UnitResult<ApiError>> SignOutAsync() => api.PostAsync("api/account/logout");
}
