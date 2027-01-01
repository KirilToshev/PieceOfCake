namespace PieceOfCake.Contracts.Common;

public record PageDto<T>
{
    public required IReadOnlyCollection<T> Items { get; init; }

    /// <summary>
    /// Send it back as <see cref="PageQueryDto.After"/> to get the next page. Empty when this is the last one.
    /// What it contains can change, so the apps shouldn't read it.
    /// </summary>
    public string? Next { get; init; }
}
