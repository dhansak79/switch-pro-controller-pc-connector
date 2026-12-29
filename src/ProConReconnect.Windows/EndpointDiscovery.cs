using ProConReconnect.Core;
using Windows.Devices.Enumeration;

namespace ProConReconnect.Windows;

internal sealed record EndpointSnapshot(IReadOnlyList<IDeviceView> Endpoints, bool Complete);

internal sealed class EndpointDiscovery : IDisposable
{
    private const string Selector = "System.Devices.Aep.ProtocolId:=\"{e0cbf06c-cd8b-4647-bb8a-263b43f0f974}\"";
    private readonly Dictionary<string, IDeviceView> endpoints = new(StringComparer.Ordinal);
    private readonly object gate = new();
    private readonly BluetoothAddress? target;
    private readonly WatcherBindings watcher;
    private readonly IDisposable[] subscriptions;
    private readonly DiscoveryRequest request;
    private readonly TaskCompletionSource found = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource stopped = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private bool enumerationCompleted;

    private EndpointDiscovery(DiscoveryRequest request)
    {
        this.request = request;
        target = request.Target;
        watcher = request.Api.CreateWatcher(Selector, ["System.Devices.Aep.DeviceAddress"]);
        subscriptions = [watcher.Added(Added), watcher.Updated(Updated), watcher.Removed(Removed),
            watcher.Stopped(Stopped), watcher.EnumerationCompleted(EnumerationCompleted)];
    }

    internal static async Task<EndpointSnapshot> ReadAsync(DiscoveryRequest request, CancellationToken cancellationToken)
    {
        using var discovery = new EndpointDiscovery(request);
        return await discovery.CaptureAsync(request.Duration, cancellationToken);
    }

    private async Task<EndpointSnapshot> CaptureAsync(TimeSpan duration, CancellationToken cancellationToken)
    {
        watcher.Start();
        await Task.WhenAny(Task.Delay(duration, request.Clock, cancellationToken), stopped.Task, found.Task);
        cancellationToken.ThrowIfCancellationRequested();
        if (stopped.Task.IsCompleted) throw new InvalidOperationException("Bluetooth discovery watcher stopped unexpectedly.");
        watcher.Stop();
        await stopped.Task.WaitAsync(TimeSpan.FromSeconds(5), request.Clock, cancellationToken);
        lock (gate) return new(endpoints.Values.ToArray(), enumerationCompleted);
    }

    private void Added(IDeviceView item)
    {
        lock (gate)
        {
            endpoints[item.Id] = item;
            SignalTarget(item);
        }
    }

    private void Updated(DeviceChange update)
    {
        lock (gate)
        {
            if (!endpoints.TryGetValue(update.Id, out var item)) return;
            item.Update(update.Payload);
            SignalTarget(item);
        }
    }

    private void SignalTarget(IDeviceView item)
    {
        if (target is not null && AddressOf(item) == target) found.TrySetResult();
    }

    private void Removed(string id) { lock (gate) endpoints.Remove(id); }
    private void Stopped() => stopped.TrySetResult();
    private void EnumerationCompleted() { lock (gate) enumerationCompleted = true; }

    internal static BluetoothAddress? AddressOf(IDeviceView endpoint)
    {
        if (!endpoint.Properties.TryGetValue("System.Devices.Aep.DeviceAddress", out var raw) || raw is not string value)
            return null;
        try { return BluetoothAddress.Parse(value); }
        catch (ArgumentException) { return null; }
    }

    public void Dispose()
    {
        if (watcher.Status() is DeviceWatcherStatus.Started or DeviceWatcherStatus.EnumerationCompleted) watcher.Stop();
        foreach (var subscription in subscriptions) subscription.Dispose();
    }
}

internal sealed record DiscoveryRequest(IDeviceApi Api, TimeSpan Duration, BluetoothAddress? Target)
{
    internal TimeProvider Clock { get; init; } = TimeProvider.System;
}
