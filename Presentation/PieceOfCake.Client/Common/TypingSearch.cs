namespace PieceOfCake.Client.Common;

/// <summary>
/// Searches while people type. Only the answer to the latest text is shown.
/// </summary>
internal class TypingSearch
{
    /// <summary>
    /// Without typing for this long, people are waiting for an answer. So there is one request, and not one per letter.
    /// </summary>
    public static readonly TimeSpan TypingPause = TimeSpan.FromMilliseconds(300);

    private CancellationTokenSource _cancellation = new();

    /// <summary>
    /// Ends when the search is finished, or when people type on.
    /// </summary>
    public Task Latest { get; private set; } = Task.CompletedTask;

    public void Cancel() => _cancellation.Cancel();

    public void Start<T>(TimeSpan pause, Func<CancellationToken, Task<T>> search, Action<T> show)
    {
        _cancellation.Cancel();
        _cancellation = new CancellationTokenSource();
        Latest = SearchAsync(pause, search, show, _cancellation.Token);
    }

    private static async Task SearchAsync<T>(
        TimeSpan pause, Func<CancellationToken, Task<T>> search, Action<T> show, CancellationToken cancellationToken)
    {
        try
        {
            await Task.Delay(pause, cancellationToken);
            var answer = await search(cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            show(answer);
        }
        catch (OperationCanceledException)
        {
            // People typed on or chose something, so nobody needs this answer.
        }
    }
}
