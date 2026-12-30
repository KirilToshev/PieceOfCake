using System.Net;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Localization;
using PieceOfCake.Client.Accounts;
using PieceOfCake.Client.Api;
using PieceOfCake.Client.Texts;
using PieceOfCake.Contracts.AccountFeature;

namespace PieceOfCake.Client.Users;

/// <summary>
/// One user, and what they may do.
/// </summary>
/// <param name="canManageAdmin">Who is signed in may take the admin role away from this user, and choose whether they manage administrators.</param>
public partial class UserViewModel(ApiClient api, IStringLocalizer<AppTexts> texts, UserAccessGetDto user, bool canManageAdmin) : ObservableObject
{
    private readonly AccessChoice _role =
        new(Session.AdminRole, $"api/roles/{Session.AdminRole}/users", texts["Administrator"], user.IsAdmin);

    private readonly IReadOnlyList<AccessChoice> _claims =
    [
        new("canEdit", "api/claims/canEdit/users", texts["CanEdit"], user.Claims.Contains("canEdit")),
        new("canReview", "api/claims/canReview/users", texts["CanReview"], user.Claims.Contains("canReview"))
    ];

    private readonly AccessChoice _manageAdmin =
        new("canManageAdmin", "api/claims/canManageAdmin/users", texts["CanManageAdmin"], user.Claims.Contains("canManageAdmin"));

    private bool _isSaving;

    public Guid Id => user.Id;

    public string Email => user.Email;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Claims), nameof(IsManager), nameof(CanChangeRole), nameof(RoleQuestion))]
    public partial bool IsAdmin { get; private set; } = user.IsAdmin;

    /// <summary>
    /// Administrators may edit and review anyway, so the only choice for them is whether they manage the others.
    /// </summary>
    public IReadOnlyList<AccessChoice> Claims => !IsAdmin ? _claims : canManageAdmin ? [_manageAdmin] : [];

    /// <summary>
    /// Manages the other administrators. For people who see it but can't change it.
    /// </summary>
    public bool IsManager => IsAdmin && !canManageAdmin && _manageAdmin.IsGivenInApi;

    /// <summary>
    /// Every administrator can give the role, but not everyone can take it away. The API checks it again.
    /// </summary>
    public bool CanChangeRole => !IsAdmin || canManageAdmin;

    /// <summary>
    /// Also warns people who can't undo it themselves.
    /// </summary>
    public string RoleQuestion =>
        texts[IsAdmin ? "TakeAdminRoleQuestion" : canManageAdmin ? "GiveAdminRoleQuestion" : "GiveAdminRoleForGoodQuestion", Email];

    /// <summary>
    /// Asks before the role is given or taken away. An administrator may do everything, so one wrong click would be too easy.
    /// </summary>
    [ObservableProperty]
    public partial bool IsConfirmingRole { get; private set; }

    [ObservableProperty]
    public partial bool IsChangingRole { get; private set; }

    /// <summary>
    /// Why the last change wasn't saved.
    /// </summary>
    [ObservableProperty]
    public partial string? Error { get; private set; }

    [RelayCommand]
    private void AskRole() => (IsConfirmingRole, Error) = (true, null);

    [RelayCommand]
    private void CancelRole() => IsConfirmingRole = false;

    /// <summary>
    /// The answer to the question is yes. <see cref="SaveAsync"/> then gives the role, or takes it away.
    /// </summary>
    /// <returns>Whether there is something to save.</returns>
    internal bool ConfirmRole()
    {
        if (!IsConfirmingRole || IsChangingRole)
            return false;

        (IsChangingRole, _role.IsGiven) = (true, !IsAdmin);
        return true;
    }

    /// <summary>
    /// Gives and takes away what was changed. One at a time, because the API refuses two changes of the same user at once.
    /// </summary>
    /// <returns>Whether all of it is saved now. Not when an earlier call is still busy, because that one also saves this change.</returns>
    internal async Task<bool> SaveAsync()
    {
        if (_isSaving)
            return false;

        (_isSaving, Error) = (true, null);
        while (_claims.Append(_manageAdmin).Append(_role).FirstOrDefault(x => x.IsGiven != x.IsGivenInApi) is { } choice)
        {
            var isGiven = choice.IsGiven;
            var result = isGiven
                ? await api.PostAsync(choice.Url, new EmailDto(Email))
                : await api.DeleteAsync($"{choice.Url}/{Id}");
            if (result.IsSuccess)
            {
                choice.IsGivenInApi = isGiven;
            }
            else
            {
                choice.IsGiven = choice.IsGivenInApi;
                Error = result.Error.Status == HttpStatusCode.NotFound ? texts["ItemNotFound", Email] : result.Error.Text;
            }

            if (choice != _role)
                continue;

            // Only now, because the question depends on whether the user has the role.
            (IsAdmin, IsConfirmingRole, IsChangingRole) = (_role.IsGivenInApi, false, false);
            // The API takes this away together with the role.
            if (!IsAdmin)
                _manageAdmin.IsGiven = _manageAdmin.IsGivenInApi = false;
        }

        _isSaving = false;
        return Error is null;
    }
}
