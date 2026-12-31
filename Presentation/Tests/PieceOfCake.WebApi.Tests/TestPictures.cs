using System.Text;
using SkiaSharp;

namespace PieceOfCake.WebApi.Tests;

/// <summary>
/// Real picture files, like the web app uploads them.
/// </summary>
internal static class TestPictures
{
    /// <summary>
    /// What a camera also stores in a photo.
    /// </summary>
    public const string Location = "GPS 42.6977 N 23.3219 E";

    public static byte[] New (int width = 40, int height = 30, SKEncodedImageFormat format = SKEncodedImageFormat.Jpeg)
    {
        using var bitmap = new SKBitmap(width, height);
        bitmap.Erase(SKColors.Orange);
        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(format, 90);
        return data.ToArray();
    }

    /// <summary>
    /// Adds the location to a JPEG, right after the two bytes that every JPEG starts with.
    /// </summary>
    public static byte[] AddLocation (byte[] jpeg)
    {
        byte[] text = Encoding.ASCII.GetBytes($"Exif\0\0{Location}");
        return [.. jpeg[..2], 0xFF, 0xE1, 0, (byte)(text.Length + 2), .. text, .. jpeg[2..]];
    }

    public static (int Width, int Height, SKEncodedImageFormat Format) Read (byte[] picture)
    {
        using var codec = SKCodec.Create(new SKMemoryStream(picture));
        return (codec.Info.Width, codec.Info.Height, codec.EncodedFormat);
    }
}
