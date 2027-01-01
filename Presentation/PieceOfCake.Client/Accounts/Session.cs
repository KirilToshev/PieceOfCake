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
    private readonly ILanguageSwitcher _languageSwitcher;

    private AccountGetDto? _user;

    public Session(ApiClient api, ILoginMethod loginMethod, ILanguageSwitcher languageSwitcher)
    {
        _api = api;
        _loginMethod = loginMethod;
        _languageSwitcher = languageSwitcher;
        _api.LoginRefused += () => SetUser(null);
    }

    /// <summary>
    /// Empty when nobody is signed in.
    /// </summary>
    public AccountGetDto? User => _user;

    public bool IsAdmin => User is not null && User.Roles.Contains(AdminRole);

    public event Action? Changed;

    /// <summary>
    /// Finds out whether the user is still signed in from an earlier visit.
    /// </summary>
    public async Task<UnitResult<ApiError>> LoadAsync()
    {
        var result = await _api.GetAsync<AccountGetDto>("api/account");
        if (result.IsSuccess)
        {
            await _languageSwitcher.FollowAsync(result.Value.Settings.Language);
            SetUser(result.Value);
        }

        return result;
    }

    public Task<UnitResult<ApiError>> SignInAsync(CredentialsDto credentials) =>
        _loginMethod.SignInAsync(credentials).Bind(LoadAsync);

    public Task<UnitResult<ApiError>> SignOutAsync() =>
        _loginMethod.SignOutAsync().Tap(() => SetUser(null));

    /// <param name="displayName">Empty to remove the name. Then others see the email address again.</param>
    public Task<UnitResult<ApiError>> ChangeDisplayNameAsync(string? displayName) =>
        _api.PutAsync("api/account/display-name", new DisplayNameDto(displayName))
            .Tap(() => SetUser(User is null ? null : User with { DisplayName = displayName }));

    /// <summary>
    /// Saves the language with the account, so the user gets it on every device.
    /// </summary>
    public Task<UnitResult<ApiError>> ChooseLanguageAsync(string language) =>
        _api.PutAsync("api/account/settings", new UserSettingsDto(language)).Tap(() => _languageSwitcher.SwitchAsync(language));

    /// <summary>
    /// Deletes the account of the user for good. The API ends the login too.
    /// </summary>
    public Task<UnitResult<ApiError>> DeleteAccountAsync(string password) =>
        _api.PostAsync("api/account/delete", new AccountDeleteDto(password)).Tap(() => SetUser(null));

    private void SetUser(AccountGetDto? user)
    {
        // In one step, because a page can send several requests at once, and an expired login refuses them all.
        var before = Interlocked.Exchange(ref _user, user);
        if (user is not null || before is not null)
            Changed?.Invoke();
    }
}
