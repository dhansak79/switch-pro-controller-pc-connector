using Windows.Devices.Bluetooth;
using Windows.Devices.Enumeration;
using Windows.Devices.Radios;

namespace ProConReconnect.Windows;

internal sealed record WinRtCalls(Func<Task<IReadOnlyList<Radio>>> Radios,
    Func<string, string[], Task<IReadOnlyList<DeviceInformation>>> Interfaces,
    Func<ulong, Task<BluetoothDevice?>> Bluetooth,
    Func<string, string[], WatcherBindings> Watcher)
{
    internal static WinRtCalls Native => new(
        () => Radio.GetRadiosAsync().AsTask(),
        async (selector, properties) => await DeviceInformation.FindAllAsync(selector, properties, DeviceInformationKind.DeviceInterface),
        address => BluetoothDevice.FromBluetoothAddressAsync(address).AsTask(),
        (selector, properties) => WinRtDeviceApi.Bind(DeviceInformation.CreateWatcher(selector, properties, DeviceInformationKind.AssociationEndpoint)));
}
