namespace ProConReconnect.Cli;

internal sealed class ConsoleCancellation : IDisposable
{
    private readonly CancellationTokenSource source = new();
    internal CancellationToken Token => source.Token;

    internal ConsoleCancellation() => Console.CancelKeyPress += OnCancel;

    internal void OnCancel(object? sender, ConsoleCancelEventArgs args)
    {
        args.Cancel = true;
        source.Cancel();
    }

    public void Dispose()
    {
        Console.CancelKeyPress -= OnCancel;
        source.Dispose();
    }
}
