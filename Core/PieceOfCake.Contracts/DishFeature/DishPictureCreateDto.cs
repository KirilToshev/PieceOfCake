namespace PieceOfCake.Contracts.DishFeature;

public record DishPictureCreateDto
{
    /// <summary>
    /// A JPEG within the <see cref="PictureLimits"/>, turned the right way up. In JSON it is text, as base64.
    /// </summary>
    public required byte[] Data { get; init; }
}
