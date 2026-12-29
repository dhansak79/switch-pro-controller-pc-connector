using Windows.Devices.Enumeration;
using Windows.Devices.Radios;
using Windows.Devices.Bluetooth;

namespace ProConReconnect.Windows;

internal sealed record RadioSample(RadioKind Kind, RadioState State);
internal sealed record DeviceChange(string Id, object Payload);

internal interface IDeviceView
{
    string Id { get; }
    string Name { get; }
    IReadOnlyDictionary<string, object> Properties { get; }
    bool IsPaired { get; }
    bool CanPair { get; }
    void Update(object update);
}

internal sealed record DeviceGetters(Func<string> Id, Func<string> Name,
    Func<IReadOnlyDictionary<string, object>> Properties, Func<bool> IsPaired, Func<bool> CanPair);

internal sealed class DeviceView<TUpdate>(DeviceGetters getters, Action<TUpdate> update) : IDeviceView
{
    public string Id => getters.Id();
    public string Name => getters.Name();
    public IReadOnlyDictionary<string, object> Properties => getters.Properties();
    public bool IsPaired => getters.IsPaired();
    public bool CanPair => getters.CanPair();
    public void Update(object value) => update((TUpdate)value);
}

internal sealed record WatcherBindings(Action Start, Action Stop, Func<DeviceWatcherStatus> Status,
    Func<Action<IDeviceView>, IDisposable> Added, Func<Action<DeviceChange>, IDisposable> Updated,
    Func<Action<string>, IDisposable> Removed, Func<Action, IDisposable> Stopped,
    Func<Action, IDisposable> EnumerationCompleted);

internal interface IDeviceApi
{
    TimeProvider Clock { get; }
    Task<IReadOnlyList<RadioSample>> RadiosAsync();
    Task<IReadOnlyList<IDeviceView>> InterfacesAsync(string selector, string[] properties);
    Task<BluetoothConnectionStatus?> ConnectionAsync(ulong address);
    WatcherBindings CreateWatcher(string selector, string[] properties);
}
