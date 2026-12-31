using CSharpFunctionalExtensions;
using PieceOfCake.Application.DishFeature.Services;
using PieceOfCake.Contracts.DishFeature;
using PieceOfCake.Core.Common.Resources;
using SkiaSharp;

namespace PieceOfCake.WebApi.Pictures;

public class PictureShrinker(IResources resources) : IPictureShrinker
{
    /// <summary>
    /// In pixels. Sharp on a card in a list, also on a phone.
    /// </summary>
    public const int LongestSideSmall = 400;

    // Smaller files, and hardly anyone sees the difference.
    private const int Quality = 80;

    public Result<ShrunkPicture> Shrink (byte[] data)
    {
        using var stream = new SKMemoryStream(data);
        using var codec = SKCodec.Create(stream);
        // Checks the size before it reads the whole picture. A small file can contain one that doesn't fit in the memory.
        if (codec is not { EncodedFormat: SKEncodedImageFormat.Jpeg }
            || Math.Max(codec.Info.Width, codec.Info.Height) > PictureLimits.LongestSide)
            return Invalid();

        using var picture = SKBitmap.Decode(codec);
        return picture is null
            ? Invalid()
            : new ShrunkPicture(Draw(picture, PictureLimits.LongestSide), Draw(picture, LongestSideSmall));
    }

    private Result<ShrunkPicture> Invalid () =>
        Result.Failure<ShrunkPicture>(resources.GenereteSentence(x => x.UserErrors.PictureIsInvalid));

    private static byte[] Draw (SKBitmap picture, int longestSide)
    {
        // Never makes it larger.
        var scale = Math.Min(1f, (float)longestSide / Math.Max(picture.Width, picture.Height));
        var size = new SKImageInfo(Scale(picture.Width), Scale(picture.Height));
        using var resized = picture.Resize(size, new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
        using var image = SKImage.FromBitmap(resized);
        using var jpeg = image.Encode(SKEncodedImageFormat.Jpeg, Quality);
        return jpeg.ToArray();

        int Scale (int side) => Math.Max(1, (int)Math.Round(side * scale));
    }
}
