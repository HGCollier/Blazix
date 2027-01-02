namespace Blazix.Docs.Components.Docs;

/// <summary>Takes back a copy button's "Copied" 2 seconds after the last copy.</summary>
internal sealed class CopiedReset : IDisposable
{
    private CancellationTokenSource? _cancellation;

    /// <summary>Runs <paramref name="clear"/> in 2 seconds, instead of the one still waiting.</summary>
    public void Restart(Func<Task> clear)
    {
        Dispose();
        _cancellation = new CancellationTokenSource();
        var token = _cancellation.Token;
        _ = Task.Delay(TimeSpan.FromSeconds(2), token)
            .ContinueWith(_ => clear(), token, TaskContinuationOptions.OnlyOnRanToCompletion, TaskScheduler.Default);
    }

    public void Dispose()
    {
        _cancellation?.Cancel();
        _cancellation?.Dispose();
        _cancellation = null;
    }
}
