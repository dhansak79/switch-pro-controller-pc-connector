using Windows.Devices.Bluetooth;
using Windows.Devices.Enumeration;
using Windows.Devices.Radios;

namespace ProConReconnect.Windows.Tests;

public sealed class WinRtBindingTests
{
    [Fact(Timeout = 2000)]
    public async Task RadioBindingAwaitsThePlatformAndPreservesAnEmptyEnumeration()
    {
        var pending = new TaskCompletionSource<IReadOnlyList<Radio>>();
        var calls = Calls() with { Radios = () => pending.Task };
        var result = new WinRtDeviceApi(calls).RadiosAsync();
        Assert.False(result.IsCompleted);
        pending.SetResult([]);
        Assert.Empty(await result);
    }

    [Fact(Timeout = 2000)]
    public async Task HidBindingForwardsSelectorAndPropertiesToThePlatform()
    {
        string[] properties = ["instance-id"];
        var calls = Calls() with { Interfaces = (selector, requested) =>
        {
            Assert.Equal("selected-hid", selector);
            Assert.Same(properties, requested);
            return Task.FromResult<IReadOnlyList<DeviceInformation>>([]);
        } };
        Assert.Empty(await new WinRtDeviceApi(calls).InterfacesAsync("selected-hid", properties));
    }

    [Fact(Timeout = 2000)]
    public async Task BluetoothBindingForwardsTheAddressAndKeepsAMissingObjectUnknown()
    {
        var calls = Calls() with { Bluetooth = address =>
        {
            Assert.Equal(0xA1B2C3D41234UL, address);
            return Task.FromResult<BluetoothDevice?>(null);
        } };
        Assert.Null(await new WinRtDeviceApi(calls).ConnectionAsync(0xA1B2C3D41234));
    }

    [Fact]
    public void WatcherBindingCreatesAnUnstartedWatcherWithoutAccessingHardware()
    {
        var fake = new FakeWatcher();
        var bindings = fake.Bindings;
        string[] properties = ["address"];
        var calls = Calls() with { Watcher = (selector, requested) =>
        {
            Assert.Equal("classic-endpoints", selector);
            Assert.Same(properties, requested);
            return bindings;
        } };
        var watcher = new WinRtDeviceApi(calls).CreateWatcher("classic-endpoints", properties);
        Assert.Same(bindings, watcher);
        Assert.Equal(DeviceWatcherStatus.Created, watcher.Status());
        Assert.NotNull(watcher.Start);
        Assert.NotNull(watcher.Stop);
    }

    private static WinRtCalls Calls() => new(
        () => Task.FromResult<IReadOnlyList<Radio>>([]),
        (_, _) => Task.FromResult<IReadOnlyList<DeviceInformation>>([]),
        _ => Task.FromResult<BluetoothDevice?>(null),
        (_, _) => new FakeWatcher().Bindings);
}
