using CSharpFunctionalExtensions;
using PieceOfCake.Client.Api;
using PieceOfCake.Contracts.AccountFeature;

namespace PieceOfCake.Client.Accounts;

/// <summary>
/// Who is signed in. There is one for the whole app.
/// </summary>
public class Session
{
    /// <summary>
    /// What the API calls the only role.
    /// </summary>
    public const string AdminRole = "admin";

    private readonly ApiClient _api;
    private readonly ILoginMethod _loginMethod;

    public Session(ApiClient api, ILoginMethod loginMethod)
    {
        _api = api;
        _loginMethod = loginMethod;
        _api.LoginRefused += () => SetUser(null);
    }

    /// <summary>
    /// Empty when nobody is signed in.
    /// </summary>
    public AccountGetDto? User { get; private set; }

    public bool IsAdmin => User is not null && User.Roles.Contains(AdminRole);

    public event Action? Changed;

    /// <summary>
    /// Finds out whether the user is still signed in from an earlier visit.
    /// </summary>
    public async Task<UnitResult<ApiError>> LoadAsync()
    {
        var result = await _api.GetAsync<AccountGetDto>("api/account");
        if (result.IsSuccess)
            SetUser(result.Value);
        return result;
    }

    public Task<UnitResult<ApiError>> SignInAsync(CredentialsDto credentials) =>
        _loginMethod.SignInAsync(credentials).Bind(LoadAsync);

    public Task<UnitResult<ApiError>> SignOutAsync() =>
        _loginMethod.SignOutAsync().Tap(() => SetUser(null));

    /// <summary>
    /// Deletes the account of the user for good. The API ends the login too.
    /// </summary>
    public Task<UnitResult<ApiError>> DeleteAccountAsync(string password) =>
        _api.PostAsync("api/account/delete", new AccountDeleteDto(password)).Tap(() => SetUser(null));

    private void SetUser(AccountGetDto? user)
    {
        if (user is null && User is null)
            return;

        User = user;
        Changed?.Invoke();
    }
}
