using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Localization;
using PieceOfCake.Client.Accounts;
using PieceOfCake.Client.Api;
using PieceOfCake.Client.Common;
using PieceOfCake.Client.Texts;
using PieceOfCake.Contracts.AccountFeature;

namespace PieceOfCake.Client.Users;

/// <summary>
/// Everyone who has an account, where an administrator chooses what they may do.
/// </summary>
public partial class UserListViewModel(ApiClient api, Session session, IStringLocalizer<AppTexts> texts) : ObservableObject
{
    private readonly TypingSearch _search = new();

    /// <summary>
    /// Only shows the users with this text in their email address.
    /// </summary>
    [ObservableProperty]
    public partial string Search { get; set; } = "";

    /// <summary>
    /// The API returns a limited number. Those who may do more than others come first.
    /// </summary>
    [ObservableProperty]
    public partial IReadOnlyList<UserViewModel> Users { get; private set; } = [];

    /// <summary>
    /// Why there is no list.
    /// </summary>
    [ObservableProperty]
    public partial string? Error { get; private set; }

    /// <summary>
    /// Why the list doesn't fit the search.
    /// </summary>
    [ObservableProperty]
    public partial string? SearchError { get; private set; }

    /// <summary>
    /// That nobody was found, or not everyone is in the list.
    /// </summary>
    [ObservableProperty]
    public partial string? Hint { get; private set; }

    /// <summary>
    /// Whose change was just saved.
    /// </summary>
    [ObservableProperty]
    public partial string? Status { get; private set; }

    /// <summary>
    /// The latest search. Ends when it is finished, or when people type on.
    /// </summary>
    public Task Searching => _search.Latest;

    private string Url => $"api/users?text={Uri.EscapeDataString(Search.Trim())}";

    [RelayCommand]
    private async Task LoadAsync(CancellationToken cancellationToken)
    {
        var result = await api.GetAsync<UserListGetDto>(Url, cancellationToken);
        Error = result.IsFailure ? result.Error.Text : null;
        if (result.IsSuccess)
            Show(result.Value);
    }

    /// <summary>
    /// Saves what was changed for this user. People can already change the next one in the meantime.
    /// </summary>
    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task SaveAsync(UserViewModel user)
    {
        Status = null;
        if (await user.SaveAsync())
            Status = texts["AccessSaved", user.Email];
    }

    /// <summary>
    /// Gives the role "admin" to this user, or takes it away. Only after the question of <see cref="UserViewModel.AskRoleCommand"/>.
    /// </summary>
    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task ChangeRoleAsync(UserViewModel user)
    {
        if (user.ConfirmRole())
            await SaveAsync(user);
    }

    partial void OnSearchChanged(string value)
    {
        (SearchError, Status) = (null, null);
        var url = Url;
        _search.Start(TypingSearch.TypingPause, cancellationToken => api.GetAsync<UserListGetDto>(url, cancellationToken), result =>
        {
            if (result.IsSuccess)
                Show(result.Value);
            else
                (Users, Hint, SearchError) = ([], null, result.Error.Text);
        });
    }

    private void Show(UserListGetDto found)
    {
        // Nobody can do it for themselves, so there is always someone left who manages the administrators.
        Users = [.. found.Users.Select(x => new UserViewModel(api, texts, x,
            canManageAdmin: session.User is { CanManageAdmin: true } me && me.Id != x.Id))];
        Hint = null;
        if (found.HasMore)
            Hint = texts["MoreUsers"];
        else if (Users.Count == 0)
            Hint = texts["NoUsers"];
    }
}
