namespace PieceOfCake.Client.Dishes;

/// <summary>
/// A photo on the device, which isn't uploaded yet.
/// </summary>
/// <param name="Size">In bytes.</param>
/// <param name="ShrinkAsync">Turns it into a JPEG within the limits of the API. Each app does that in its own way.
/// Returns null when the device can't open it as a picture.</param>
public record ChosenPicture(string Name, long Size, Func<Task<byte[]?>> ShrinkAsync);
