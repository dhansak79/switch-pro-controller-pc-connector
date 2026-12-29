using Windows.Devices.Bluetooth;
using Windows.Devices.Enumeration;
using Windows.Devices.Radios;
using Windows.Foundation;

namespace ProConReconnect.Windows;

internal sealed class WinRtDeviceApi : IDeviceApi
{
    private readonly WinRtCalls calls;
    internal WinRtDeviceApi() : this(WinRtCalls.Native) { }
    internal WinRtDeviceApi(WinRtCalls calls) => this.calls = calls;
    public TimeProvider Clock => TimeProvider.System;
    public async Task<IReadOnlyList<RadioSample>> RadiosAsync()
    {
        var radios = await calls.Radios();
        return radios.Select(r => new RadioSample(r.Kind, r.State)).ToArray();
    }

    public async Task<IReadOnlyList<IDeviceView>> InterfacesAsync(string selector, string[] properties)
    {
        var devices = await calls.Interfaces(selector, properties);
        return devices.Select(Wrap).ToArray();
    }

    public Task<BluetoothConnectionStatus?> ConnectionAsync(ulong address) =>
        ReadConnectionAsync(calls.Bluetooth(address), d => d.ConnectionStatus);

    internal static async Task<BluetoothConnectionStatus?> ReadConnectionAsync<T>(Task<T?> pending,
        Func<T, BluetoothConnectionStatus> status) where T : class, IDisposable
    {
        using var device = await pending;
        return device is null ? null : status(device);
    }

    internal static IDeviceView Wrap(DeviceInformation value) => new DeviceView<DeviceInformationUpdate>(
        new(() => value.Id, () => value.Name, () => value.Properties,
            () => value.Pairing.IsPaired, () => value.Pairing.CanPair), value.Update);

    public WatcherBindings CreateWatcher(string selector, string[] properties)
    {
        var watcher = calls.Watcher(selector, properties);
        return watcher;
    }

    internal static WatcherBindings Bind(DeviceWatcher watcher) => new(
        watcher.Start, watcher.Stop, () => watcher.Status,
        callback => new EventSubscription<TypedEventHandler<DeviceWatcher, DeviceInformation>>(
            h => watcher.Added += h, h => watcher.Added -= h, (_, value) => callback(Wrap(value))),
        callback => new EventSubscription<TypedEventHandler<DeviceWatcher, DeviceInformationUpdate>>(
            h => watcher.Updated += h, h => watcher.Updated -= h, (_, value) => callback(new(value.Id, value))),
        callback => new EventSubscription<TypedEventHandler<DeviceWatcher, DeviceInformationUpdate>>(
            h => watcher.Removed += h, h => watcher.Removed -= h, (_, value) => callback(value.Id)),
        callback => new EventSubscription<TypedEventHandler<DeviceWatcher, object>>(
            h => watcher.Stopped += h, h => watcher.Stopped -= h, (_, _) => callback()),
        callback => new EventSubscription<TypedEventHandler<DeviceWatcher, object>>(
            h => watcher.EnumerationCompleted += h, h => watcher.EnumerationCompleted -= h, (_, _) => callback()));
}
