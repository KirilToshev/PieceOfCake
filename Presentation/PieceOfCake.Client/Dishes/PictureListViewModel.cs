using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Extensions.Localization;
using PieceOfCake.Client.Api;
using PieceOfCake.Client.Texts;
using PieceOfCake.Contracts.DishFeature;

namespace PieceOfCake.Client.Dishes;

/// <summary>
/// The pictures in the form of a dish. New ones are uploaded at once, but only get to the dish when people save it.
/// </summary>
public partial class PictureListViewModel(ApiClient api, IStringLocalizer<AppTexts> texts) : ObservableObject
{
    /// <summary>
    /// For a photo straight from the camera. Much larger ones take a phone too long to shrink.
    /// </summary>
    private const int MaxFileMegabytes = 15;

    /// <summary>
    /// In their order. The first one is for lists.
    /// </summary>
    public ObservableCollection<Guid> Ids { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanAdd))]
    public partial bool IsUploading { get; private set; }

    /// <summary>
    /// Why some of the photos weren't added. One text for each problem.
    /// </summary>
    [ObservableProperty]
    public partial IReadOnlyList<string> Errors { get; private set; } = [];

    /// <summary>
    /// What just happened, for people who can't see it.
    /// </summary>
    [ObservableProperty]
    public partial string? Notice { get; private set; }

    public bool CanAdd => !IsUploading && Ids.Count < PictureLimits.MaxPictures;

    /// <param name="isSmall">The version for lists.</param>
    public static string GetAddress(Guid id, bool isSmall) => $"api/pictures/{id}{(isSmall ? "/small" : "")}";

    public void Show(IEnumerable<Guid> ids)
    {
        (Errors, Notice) = ([], null);
        Ids.Clear();
        foreach (var id in ids)
            Ids.Add(id);
    }

    public async Task AddAsync(IEnumerable<ChosenPicture> pictures)
    {
        (IsUploading, Errors, Notice) = (true, [], null);
        var errors = new List<string>();
        try
        {
            // One by one, because a phone may not have the memory for five large photos at once.
            foreach (var picture in pictures)
            {
                if (Ids.Count == PictureLimits.MaxPictures)
                {
                    errors.Add(texts["TooManyPictures", PictureLimits.MaxPictures]);
                    break;
                }

                if (await UploadAsync(picture) is { } error)
                    errors.Add(error);
            }
        }
        finally
        {
            (IsUploading, Errors) = (false, errors);
        }
    }

    /// <returns>What went wrong.</returns>
    private async Task<string?> UploadAsync(ChosenPicture picture)
    {
        if (picture.Size > MaxFileMegabytes * 1024L * 1024)
            return texts["PictureTooLarge", picture.Name, MaxFileMegabytes];

        if (await picture.ShrinkAsync() is not { } data)
            return texts["PictureUnreadable", picture.Name];

        var result = await api.PostAsync<DishPictureDto>("api/pictures", new DishPictureCreateDto { Data = data });
        if (result.IsFailure)
            return $"{picture.Name}: {result.Error.Text}";

        Ids.Add(result.Value.Id);
        return null;
    }

    public void MoveUp(Guid id) => Move(id, -1);

    public void MoveDown(Guid id) => Move(id, 1);

    private void Move(Guid id, int places)
    {
        var position = Ids.IndexOf(id) + places;
        if (position < 0 || position >= Ids.Count)
            return;

        Ids.Move(position - places, position);
        Notice = texts["PictureMoved", position + 1, Ids.Count];
    }

    public void Remove(Guid id)
    {
        Ids.Remove(id);
        (Errors, Notice) = ([], texts["PictureRemoved", Ids.Count]);
    }
}
