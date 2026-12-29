using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PieceOfCake.Client.Api;

namespace PieceOfCake.Client.Common;

/// <summary>
/// Deletes one item. That can't be undone, so it asks first.
/// </summary>
/// <param name="url">The address of the item in the API.</param>
/// <param name="explain">The text for the user when the API refuses.</param>
public partial class DeleteViewModel(ApiClient api, string url, Func<ApiError, string> explain) : ObservableObject
{
    [ObservableProperty]
    public partial bool IsConfirming { get; private set; }

    [ObservableProperty]
    public partial string? Error { get; private set; }

    [ObservableProperty]
    public partial bool IsDeleted { get; private set; }

    [RelayCommand]
    private void Ask() => (IsConfirming, Error) = (true, null);

    [RelayCommand]
    private void Cancel() => (IsConfirming, Error) = (false, null);

    [RelayCommand]
    private async Task DeleteAsync()
    {
        if (!IsConfirming)
            return;

        var result = await api.DeleteAsync(url);
        if (result.IsSuccess)
            IsDeleted = true;
        else
            (IsConfirming, Error) = (false, explain(result.Error));
    }
}
