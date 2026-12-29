namespace ProConReconnect.Windows;

internal sealed class EventSubscription<T> : IDisposable where T : Delegate
{
    private readonly Action<T> remove;
    private readonly T handler;

    public EventSubscription(Action<T> add, Action<T> remove, T handler)
    {
        this.remove = remove;
        this.handler = handler;
        add(handler);
    }

    public void Dispose() => remove(handler);
}
