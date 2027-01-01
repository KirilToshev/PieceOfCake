using System.Net;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Localization;
using PieceOfCake.Client.Api;
using PieceOfCake.Client.Common;
using PieceOfCake.Client.Texts;
using PieceOfCake.Contracts.Common;

namespace PieceOfCake.Client.NamedItems;

/// <summary>
/// One row in a list of things with a name, such as the products: gives the item another name, or deletes it.
/// </summary>
public partial class NamedItemViewModel : ObservableObject
{
    private readonly ApiClient _api;
    private readonly IStringLocalizer<AppTexts> _texts;
    private readonly string _url;

    /// <param name="url">The address of the item in the API.</param>
    public NamedItemViewModel(ApiClient api, IStringLocalizer<AppTexts> texts, string url, IdNameDto<Guid> item, bool canChange)
    {
        (_api, _texts, _url) = (api, texts, url);
        (Id, Name, CanChange) = (item.Id, item.Name, canChange);
        Deletion = new DeleteViewModel(api, url, Explain);
    }

    public Guid Id { get; }

    /// <summary>
    /// Whether the user may change and delete it.
    /// </summary>
    public bool CanChange { get; }

    /// <summary>
    /// What else people should know about it. Usually empty.
    /// </summary>
    public virtual string? Note => null;

    [ObservableProperty]
    public partial string Name { get; private set; }

    [ObservableProperty]
    public partial bool IsChanging { get; private set; }

    [ObservableProperty]
    public partial string NewName { get; set; } = "";

    /// <summary>
    /// Why the new name isn't saved.
    /// </summary>
    [ObservableProperty]
    public partial string? Error { get; private set; }

    public DeleteViewModel Deletion { get; }

    [RelayCommand]
    private void Change()
    {
        Deletion.CancelCommand.Execute(null);
        (IsChanging, NewName, Error) = (true, Name, null);
    }

    [RelayCommand]
    private void Cancel() => IsChanging = false;

    [RelayCommand]
    private async Task SaveAsync()
    {
        Error = null;
        var result = await _api.PutAsync<IdNameDto<Guid>>(_url, new IdNameDto<Guid> { Id = Id, Name = NewName.Trim() });
        if (result.IsSuccess)
            (Name, IsChanging) = (result.Value.Name, false);
        else
            Error = Explain(result.Error);
    }

    /// <summary>
    /// For a missing item, the text of the API is about ids, which people don't know.
    /// </summary>
    internal string Explain(ApiError error) =>
        error.Status == HttpStatusCode.NotFound ? _texts["ItemNotFound", Name] : error.Text;
}
