using CSharpFunctionalExtensions;

namespace PieceOfCake.Application.DishFeature.Services;

public interface IPictureShrinker
{
    /// <summary>
    /// Draws the picture again in two sizes, both as JPEG. That proves that it is one, and leaves out everything else in the file,
    /// such as the place where the photo was taken.
    /// </summary>
    /// <returns>Fails when it isn't a JPEG within the limits.</returns>
    Result<ShrunkPicture> Shrink (byte[] data);
}

/// <param name="Small">For lists.</param>
public record ShrunkPicture(byte[] Large, byte[] Small);
