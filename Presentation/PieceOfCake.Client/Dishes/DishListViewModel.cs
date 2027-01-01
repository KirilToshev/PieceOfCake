using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Localization;
using PieceOfCake.Client.Accounts;
using PieceOfCake.Client.Api;
using PieceOfCake.Client.Common;
using PieceOfCake.Client.Texts;
using PieceOfCake.Contracts.Common;
using PieceOfCake.Contracts.DishFeature;

namespace PieceOfCake.Client.Dishes;

/// <summary>
/// The user's own private dishes, and below them the public ones of everyone.
/// </summary>
public partial class DishListViewModel : ObservableObject
{
    /// <summary>
    /// Few, so the public dishes are in sight too.
    /// </summary>
    private const int FirstPrivateDishes = 5;

    private readonly Session _session;
    private readonly IStringLocalizer<AppTexts> _texts;

    public DishListViewModel(ApiClient api, Session session, IStringLocalizer<AppTexts> texts)
    {
        _session = session;
        _texts = texts;
        PrivateDishes = new(api.GetAsync<PageDto<DishDto>>, x => x.Id, FirstPrivateDishes);
        PublicDishes = new(api.GetAsync<PageDto<DishDto>>, x => x.Id);
        foreach (var list in new[] { PrivateDishes, PublicDishes })
            list.PropertyChanged += (_, _) =>
            {
                OnPropertyChanged(nameof(Hint));
                OnPropertyChanged(nameof(PrivateHint));
            };
    }

    public PagedList<DishDto> PrivateDishes { get; }

    /// <summary>
    /// Also the user's own ones, once they are approved.
    /// </summary>
    public PagedList<DishDto> PublicDishes { get; }

    /// <summary>
    /// Only shows the dishes with this text in their name, in both lists.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Hint), nameof(PrivateHint))]
    public partial string Search { get; set; } = "";

    /// <summary>
    /// Also searches the private dishes of others. Without a search it changes nothing.
    /// </summary>
    [ObservableProperty]
    public partial bool IncludePrivate { get; set; }

    /// <summary>
    /// Why there are no lists. After a search, each list has its own error.
    /// </summary>
    [ObservableProperty]
    public partial string? Error { get; private set; }

    /// <summary>
    /// The latest search. Ends when both lists are there, or when people type on.
    /// </summary>
    public Task Searching => Task.WhenAll(PrivateDishes.Loading, PublicDishes.Loading);

    public bool CanIncludePrivate => _session.IsAdmin;

    private bool IsSearch => !string.IsNullOrWhiteSpace(Search);

    /// <summary>
    /// That the search found nothing at all.
    /// </summary>
    public string? Hint => IsSearch && IsEmpty(PrivateDishes) && IsEmpty(PublicDishes) ? _texts["NoDishes"] : null;

    /// <summary>
    /// What to do without private dishes. Not during a search, because then there can be others.
    /// </summary>
    public string? PrivateHint => !IsSearch && IsEmpty(PrivateDishes) ? _texts["NoPrivateDishes"] : null;

    /// <summary>
    /// Nobody should read that there are no dishes while the app is still looking.
    /// </summary>
    private static bool IsEmpty(PagedList<DishDto> list) => list.Items.Count == 0 && !list.HasMore && !list.IsLoading;

    [RelayCommand]
    private async Task LoadAsync()
    {
        Error = null;
        StartPrivate(pause: default);
        StartPublic(pause: default);
        await Searching;
        Error = PrivateDishes.Error ?? PublicDishes.Error;
    }

    partial void OnSearchChanged(string value)
    {
        StartPrivate(TypingSearch.TypingPause);
        StartPublic(TypingSearch.TypingPause);
    }

    partial void OnIncludePrivateChanged(bool value)
    {
        if (IsSearch)
            StartPrivate(pause: default);
    }

    // Nobody waits for these here, but for Searching.
    private void StartPrivate(TimeSpan pause) =>
        _ = PrivateDishes.StartAsync(GetUrl($"isPrivate=true{(IsSearch && IncludePrivate ? "&includePrivate=true" : "")}"), pause);

    private void StartPublic(TimeSpan pause) => _ = PublicDishes.StartAsync(GetUrl("isPrivate=false"), pause);

    private string GetUrl(string query) =>
        $"api/dishes/page?{query}{(IsSearch ? $"&text={Uri.EscapeDataString(Search.Trim())}" : "")}";
}
