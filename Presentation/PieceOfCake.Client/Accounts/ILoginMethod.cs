using CSharpFunctionalExtensions;
using PieceOfCake.Client.Api;
using PieceOfCake.Contracts.AccountFeature;

namespace PieceOfCake.Client.Accounts;

/// <summary>
/// The part of signing in that differs per app: the web app gets a cookie, and the Android app a token.
/// </summary>
public interface ILoginMethod
{
    Task<UnitResult<ApiError>> SignInAsync(CredentialsDto credentials);

    Task<UnitResult<ApiError>> SignOutAsync();
}
