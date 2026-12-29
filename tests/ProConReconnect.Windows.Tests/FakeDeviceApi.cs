using Microsoft.Extensions.Time.Testing;
using Windows.Devices.Bluetooth;
using Windows.Devices.Enumeration;
using Windows.Devices.Radios;

namespace ProConReconnect.Windows.Tests;

internal sealed class FakeDevice : IDeviceView
{
    public string Id { get; init; } = "device-interface";
    public string Name { get; init; } = "Pro Controller";
    public Dictionary<string, object> Values { get; } = new();
    public IReadOnlyDictionary<string, object> Properties => Values;
    public bool IsPaired { get; set; } = true;
    public bool CanPair { get; set; }
    public Action<object> Apply { get; set; } = _ => { };
    public List<object> Updates { get; } = [];
    public void Update(object update) { Updates.Add(update); Apply(update); }

    internal static FakeDevice At(string address)
    {
        var device = new FakeDevice { Id = address };
        device.Values.Add("System.Devices.Aep.DeviceAddress", address);
        return device;
    }
}

internal sealed class FakeWatcher
{
    private event Action<IDeviceView>? added;
    private event Action<DeviceChange>? updated;
    private event Action<string>? removed;
    private event Action? stopped;
    private event Action? completed;
    internal DeviceWatcherStatus Status { get; set; } = DeviceWatcherStatus.Created;
    internal Action Starting { get; set; } = () => { };
    internal Action Stopping { get; set; } = () => { };
    internal bool SignalsStop { get; set; } = true;
    internal int Starts { get; private set; }
    internal int Stops { get; private set; }
    internal int Subscriptions => new Delegate?[] { added, updated, removed, stopped, completed }
        .Sum(d => d?.GetInvocationList().Length ?? 0);

    internal WatcherBindings Bindings => new(Start, Stop, () => Status,
        cb => new EventSubscription<Action<IDeviceView>>(h => added += h, h => added -= h, cb),
        cb => new EventSubscription<Action<DeviceChange>>(h => updated += h, h => updated -= h, cb),
        cb => new EventSubscription<Action<string>>(h => removed += h, h => removed -= h, cb),
        cb => new EventSubscription<Action>(h => stopped += h, h => stopped -= h, cb),
        cb => new EventSubscription<Action>(h => completed += h, h => completed -= h, cb));

    private void Start() { Starts++; Status = DeviceWatcherStatus.Started; Starting(); }
    private void Stop() { Stops++; Status = DeviceWatcherStatus.Stopped; Stopping(); if (SignalsStop) stopped?.Invoke(); }
    internal void Add(IDeviceView value) => added?.Invoke(value);
    internal void Update(string id, object payload) => updated?.Invoke(new(id, payload));
    internal void Remove(string id) => removed?.Invoke(id);
    internal void Complete() { Status = DeviceWatcherStatus.EnumerationCompleted; completed?.Invoke(); }
    internal void UnexpectedStop() { Status = DeviceWatcherStatus.Aborted; stopped?.Invoke(); }
}

internal sealed class FakeDeviceApi : IDeviceApi
{
    internal FakeTimeProvider Time { get; } = new();
    public TimeProvider Clock => Time;
    internal FakeWatcher Watcher { get; } = new();
    internal Func<Task<IReadOnlyList<RadioSample>>> RadioQuery { get; set; } =
        () => Task.FromResult<IReadOnlyList<RadioSample>>([new(RadioKind.Bluetooth, RadioState.On)]);
    internal Func<Task<IReadOnlyList<IDeviceView>>> InterfaceQuery { get; set; } =
        () => Task.FromResult<IReadOnlyList<IDeviceView>>([]);
    internal Func<ulong, Task<BluetoothConnectionStatus?>> ConnectionQuery { get; set; } =
        _ => Task.FromResult<BluetoothConnectionStatus?>(BluetoothConnectionStatus.Disconnected);
    internal string? WatcherSelector { get; private set; }
    internal string[]? WatcherProperties { get; private set; }
    internal string? InterfaceSelector { get; private set; }
    internal string[]? InterfaceProperties { get; private set; }

    public Task<IReadOnlyList<RadioSample>> RadiosAsync() => RadioQuery();
    public Task<BluetoothConnectionStatus?> ConnectionAsync(ulong address) => ConnectionQuery(address);
    public Task<IReadOnlyList<IDeviceView>> InterfacesAsync(string selector, string[] properties)
    {
        InterfaceSelector = selector;
        InterfaceProperties = properties;
        return InterfaceQuery();
    }
    public WatcherBindings CreateWatcher(string selector, string[] properties)
    {
        WatcherSelector = selector;
        WatcherProperties = properties;
        return Watcher.Bindings;
    }
}
