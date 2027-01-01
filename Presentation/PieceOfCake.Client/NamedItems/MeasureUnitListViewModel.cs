using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CSharpFunctionalExtensions;
using Microsoft.Extensions.Localization;
using PieceOfCake.Client.Accounts;
using PieceOfCake.Client.Api;
using PieceOfCake.Client.Common;
using PieceOfCake.Client.Texts;
using PieceOfCake.Contracts.Common;
using PieceOfCake.Contracts.IngredientFeature;

namespace PieceOfCake.Client.NamedItems;

/// <summary>
/// The measure units, for who may change them. People search and add with the same text,
/// so they see what is already there before they add it again.
/// </summary>
public partial class MeasureUnitListViewModel : ObservableObject
{
    private const string Url = "api/measure-units";

    private readonly ApiClient _api;
    private readonly Session _session;
    private readonly IStringLocalizer<AppTexts> _texts;

    public MeasureUnitListViewModel(ApiClient api, Session session, IStringLocalizer<AppTexts> texts)
    {
        (_api, _session, _texts) = (api, session, texts);
        MeasureUnits = new(GetPageAsync, x => x.Id);
        MeasureUnits.PropertyChanged += (_, _) => OnPropertyChanged(nameof(NewName));
    }

    public PagedList<NamedItemViewModel> MeasureUnits { get; }

    /// <summary>
    /// Only shows the measure units with this text in their name.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NewName))]
    public partial string Search { get; set; } = "";

    /// <summary>
    /// Why there is no list. After a search, the list has its own error.
    /// </summary>
    [ObservableProperty]
    public partial string? Error { get; private set; }

    /// <summary>
    /// Why the measure unit wasn't added.
    /// </summary>
    [ObservableProperty]
    public partial string? ActionError { get; private set; }

    /// <summary>
    /// What was just added or deleted.
    /// </summary>
    [ObservableProperty]
    public partial string? Status { get; private set; }

    /// <summary>
    /// The latest search. Ends when it is finished, or when people type on.
    /// </summary>
    public Task Searching => MeasureUnits.Loading;

    /// <summary>
    /// What people can add now. Empty when they typed nothing or a name that is already there, and until the search is finished.
    /// The best matches come first, so the same name is always on the first page.
    /// </summary>
    public string? NewName => Search.Trim() is { Length: > 0 } name && MeasureUnits.IsCurrent
        && !MeasureUnits.Items.Any(x => x.Name.Equals(name, StringComparison.CurrentCultureIgnoreCase)) ? name : null;

    [RelayCommand]
    private async Task LoadAsync()
    {
        Error = null;
        await StartSearchAsync(pause: default);
        Error = MeasureUnits.Error;
    }

    [RelayCommand]
    private async Task AddAsync()
    {
        if (NewName is not { } name)
            return;

        (ActionError, Status) = (null, null);
        var result = await _api.PostAsync<MeasureUnitGetDto>(Url, new MeasureUnitCreateDto { Name = name });
        if (result.IsFailure)
        {
            ActionError = result.Error.Text;
            return;
        }

        // People can search for something else by now.
        if (Search.Trim() == name)
            MeasureUnits.AddFirst(NewMeasureUnit(result.Value));
        Status = _texts["Added", result.Value.Name];
    }

    /// <summary>
    /// Takes a measure unit off the list, once it is deleted.
    /// </summary>
    [RelayCommand]
    private void Remove(NamedItemViewModel measureUnit)
    {
        MeasureUnits.Remove(x => x.Id == measureUnit.Id);
        (ActionError, Status) = (null, _texts["Deleted", measureUnit.Name]);
    }

    partial void OnSearchChanged(string value)
    {
        (ActionError, Status) = (null, null);
        // Nobody waits for it here, but for Searching.
        _ = StartSearchAsync(TypingSearch.TypingPause);
    }

    private Task StartSearchAsync(TimeSpan pause)
    {
        var text = Search.Trim();
        return MeasureUnits.StartAsync($"{Url}/page{(text.Length > 0 ? $"?text={Uri.EscapeDataString(text)}" : "")}", pause);
    }

    private Task<Result<PageDto<NamedItemViewModel>, ApiError>> GetPageAsync(string url, CancellationToken cancellationToken) =>
        _api.GetAsync<PageDto<MeasureUnitGetDto>>(url, cancellationToken).Map(page =>
            new PageDto<NamedItemViewModel> { Items = [.. page.Items.Select(NewMeasureUnit)], Next = page.Next });

    private NamedItemViewModel NewMeasureUnit(MeasureUnitGetDto dto) =>
        new(_api, _texts, $"{Url}/{dto.Id}", dto, _session.User is { CanEdit: true });
}
