using System.Net;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Extensions.Localization;
using PieceOfCake.Client.Api;
using PieceOfCake.Client.Texts;
using PieceOfCake.Contracts.AccountFeature;

namespace PieceOfCake.Client.Users;

/// <summary>
/// One user, and what they may do.
/// </summary>
public partial class UserViewModel(ApiClient api, IStringLocalizer<AppTexts> texts, UserAccessGetDto user) : ObservableObject
{
    private bool _isSaving;

    public Guid Id => user.Id;

    public string Email => user.Email;

    /// <summary>
    /// Administrators may do everything, so they have no <see cref="Claims"/> to choose.
    /// </summary>
    public bool IsAdmin => user.IsAdmin;

    public IReadOnlyList<ClaimChoice> Claims { get; } = user.IsAdmin ? [] :
    [
        new("canEdit", texts["CanEdit"], user.Claims.Contains("canEdit")),
        new("canReview", texts["CanReview"], user.Claims.Contains("canReview"))
    ];

    /// <summary>
    /// Why the last change wasn't saved.
    /// </summary>
    [ObservableProperty]
    public partial string? Error { get; private set; }

    /// <summary>
    /// Gives and takes away what was changed. One at a time, because the API refuses two changes of the same user at once.
    /// </summary>
    /// <returns>Whether all of it is saved now. Not when an earlier call is still busy, because that one also saves this change.</returns>
    internal async Task<bool> SaveAsync()
    {
        if (_isSaving)
            return false;

        (_isSaving, Error) = (true, null);
        while (Claims.FirstOrDefault(x => x.IsGiven != x.IsGivenInApi) is { } claim)
        {
            var (isGiven, url) = (claim.IsGiven, $"api/claims/{claim.Name}/users");
            var result = isGiven
                ? await api.PostAsync(url, new EmailDto(Email))
                : await api.DeleteAsync($"{url}/{Id}");
            if (result.IsSuccess)
            {
                claim.IsGivenInApi = isGiven;
                continue;
            }

            claim.IsGiven = claim.IsGivenInApi;
            Error = result.Error.Status == HttpStatusCode.NotFound ? texts["ItemNotFound", Email] : result.Error.Text;
        }

        _isSaving = false;
        return Error is null;
    }
}
