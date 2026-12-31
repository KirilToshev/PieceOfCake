using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Localization;
using PieceOfCake.Client.Api;
using PieceOfCake.Client.Texts;
using PieceOfCake.Contracts.MenuFeature;

namespace PieceOfCake.Client.Menus;

/// <summary>
/// For someone who opened the link to a menu, and is signed in: which menu it is, and joining it.
/// </summary>
public partial class InvitationViewModel(ApiClient api, IStringLocalizer<AppTexts> texts) : ObservableObject
{
    private string? _code;

    [ObservableProperty]
    public partial InvitationOverview? Invitation { get; private set; }

    /// <summary>
    /// Why there is nothing to see, for example because the link was used already.
    /// </summary>
    [ObservableProperty]
    public partial string? Error { get; private set; }

    [ObservableProperty]
    public partial string? JoinError { get; private set; }

    [ObservableProperty]
    public partial bool IsJoined { get; private set; }

    [RelayCommand]
    private async Task LoadAsync(string code, CancellationToken cancellationToken)
    {
        (_code, Invitation, Error, JoinError, IsJoined) = (code, null, null, null, false);
        var result = await api.GetAsync<InvitationGetDto>(Url(code), cancellationToken);
        if (result.IsSuccess)
            Invitation = ToOverview(result.Value);
        else
            Error = result.Error.Text;
    }

    [RelayCommand]
    private async Task JoinAsync()
    {
        if (_code is not { } code || Invitation is not { IsInMenu: false })
            return;

        JoinError = null;
        var result = await api.PostAsync($"{Url(code)}/accept");
        if (result.IsSuccess)
            IsJoined = true;
        else
            JoinError = result.Error.Text;
    }

    private static string Url(string code) => $"api/invitations/{Uri.EscapeDataString(code)}";

    private InvitationOverview ToOverview(InvitationGetDto invitation)
    {
        var menu = invitation.Menu;
        var period = MenuDates.Period(menu.StartDate, menu.EndDate);
        return new(
            menu.Id,
            menu.Owner is null ? texts["Invited"] : texts["InvitedBy", menu.Owner.Name],
            menu.Name ?? period,
            menu.Name is null ? null : period,
            invitation.PersonName,
            invitation.IsInMenu);
    }
}
