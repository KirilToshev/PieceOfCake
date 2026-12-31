namespace PieceOfCake.Contracts.DishFeature;

/// <summary>
/// The apps shrink a photo to this before they upload it, because the server is small and phones can have a slow connection.
/// </summary>
public static class PictureLimits
{
    /// <summary>
    /// For one dish.
    /// </summary>
    public const int MaxPictures = 5;

    /// <summary>
    /// In pixels, for the width and the height.
    /// </summary>
    public const int LongestSide = 1600;

    public const int MaxUploadMegabytes = 2;

    public const int MaxUploadBytes = MaxUploadMegabytes * 1024 * 1024;
}
