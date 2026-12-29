using ProConReconnect.Core;
using Windows.Devices.Bluetooth;
using Windows.Devices.Radios;

namespace ProConReconnect.Windows.Tests;

public sealed class WindowsControllerProbeTests
{
    private static readonly BluetoothAddress Target = BluetoothAddress.Parse("A1B2C3D41234");
    private const string SnapshotNote = "Snapshot only: event history, wake-attempt detection and functional input verification are not implemented.";

    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 2)]
    public async Task DiscoverySortsExactIdentitiesAndRespectsPairedFiltering(bool includeUnpaired, int count)
    {
        var api = new FakeDeviceApi();
        var high = FakeDevice.At("F1F2F3F41234");
        high.IsPaired = false;
        high.CanPair = true;
        var low = FakeDevice.At(Target.Value);
        api.Watcher.Starting = () => { api.Watcher.Add(high); api.Watcher.Add(new FakeDevice()); api.Watcher.Add(low); api.Watcher.Complete(); };
        var hid = new FakeDevice();
        hid.Values.Add("System.Devices.DeviceInstanceId", "hid");
        api.InterfaceQuery = () => Task.FromResult<IReadOnlyList<IDeviceView>>([hid]);
        var probe = new WindowsControllerProbe(api, (_, _, address) =>
        {
            Assert.Null(address);
            return new(Target, new(true, true, 0));
        });
        var result = await probe.DiscoverAsync(includeUnpaired, TimeSpan.Zero, default);
        Assert.True(result.EnumerationCompleted);
        Assert.Empty(result.Notes);
        Assert.Equal(count, result.Devices.Count);
        Assert.Equal(new(Target, "Pro Controller", true, false, true), result.Devices[0]);
        if (includeUnpaired) Assert.Equal(new(BluetoothAddress.Parse(high.Id), "Pro Controller", false, true, false), result.Devices[1]);
    }

    [Fact(Timeout = 2000)]
    public async Task PartialDiscoveryPreservesBothHidAndWatcherLimitations()
    {
        var api = new FakeDeviceApi { InterfaceQuery = () => throw new IOException() };
        var result = await new WindowsControllerProbe(api, (_, _, _) => null).DiscoverAsync(false, TimeSpan.Zero, default);
        Assert.Equal(["HID enumeration: IOException, HRESULT 0x80131620.",
            "Discovery window ended before initial enumeration completed; the device list may be incomplete."], result.Notes);
        Assert.False(result.EnumerationCompleted);
    }

    [Fact(Timeout = 2000)]
    public async Task AControllerWithoutAMatchingHidInterfaceIsNotCorroborated()
    {
        var api = new FakeDeviceApi();
        api.Watcher.Starting = () => { api.Watcher.Add(FakeDevice.At(Target.Value)); api.Watcher.Complete(); };
        var result = await new WindowsControllerProbe(api, (_, _, _) => null).DiscoverAsync(false, TimeSpan.Zero, default);
        Assert.False(Assert.Single(result.Devices).IdentityCorroborated);
    }

    [Fact(Timeout = 2000)]
    public async Task SnapshotIncludesHidAndTransportFailuresWithoutTreatingThemAsAbsence()
    {
        var api = new FakeDeviceApi { InterfaceQuery = () => throw new IOException(), ConnectionQuery = _ => throw new IOException() };
        api.Watcher.Starting = () => api.Watcher.Add(FakeDevice.At(Target.Value));
        var result = await new WindowsControllerProbe(api, (_, _, _) => null).InspectAsync(Target, default);
        Assert.Null(result.Connected);
        Assert.Null(result.HidPresent);
        Assert.Equal(["Bluetooth transport observation: IOException, HRESULT 0x80131620.",
            "HID enumeration: IOException, HRESULT 0x80131620.", SnapshotNote], result.Notes);
    }

    [Fact(Timeout = 2000)]
    public async Task DiscoveryDoesNotChooseAnUnavailableOrInaccessibleRadio()
    {
        var api = new FakeDeviceApi { RadioQuery = () => Task.FromResult<IReadOnlyList<RadioSample>>([]) };
        var probe = new WindowsControllerProbe(api, (_, _, _) => null);
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => probe.DiscoverAsync(false, TimeSpan.Zero, default));
        Assert.Equal("Discovery requires one accessible, enabled Bluetooth radio. Multiple radios are unsupported in this spike.", error.Message);
        api.RadioQuery = () => throw new IOException();
        await Assert.ThrowsAsync<InvalidOperationException>(() => probe.DiscoverAsync(false, TimeSpan.Zero, default));
        Assert.Equal(0, api.Watcher.Starts);
    }

    [Fact(Timeout = 2000)]
    public async Task SnapshotCorroboratesTheSameIdentityAndNeverClaimsInputVerification()
    {
        var api = new FakeDeviceApi { ConnectionQuery = _ => Task.FromResult<BluetoothConnectionStatus?>(BluetoothConnectionStatus.Connected) };
        api.Watcher.Starting = () => api.Watcher.Add(FakeDevice.At(Target.Value));
        var hid = new FakeDevice();
        hid.Values.Add("System.Devices.DeviceInstanceId", "hid");
        api.InterfaceQuery = () => Task.FromResult<IReadOnlyList<IDeviceView>>([hid]);
        var probe = new WindowsControllerProbe(api, (_, _, address) =>
        {
            Assert.Equal(Target, address);
            return new(Target, new(true, true, 0));
        });
        var result = await probe.InspectAsync(Target, default);
        Assert.Equal(Target.Masked, result.Device);
        Assert.True(result.RadioAvailable);
        Assert.True(result.AssociationResolved);
        Assert.True(result.Paired);
        Assert.True(result.Connected);
        Assert.True(result.HidPresent);
        Assert.True(result.HidHealthy);
        Assert.Equal(ConnectionState.HidAvailable, result.State);
        Assert.False(result.InputVerified);
        Assert.Equal(new(true, true, 0), Assert.Single(result.Hid));
        Assert.Equal(SnapshotNote, Assert.Single(result.Notes));
        Assert.InRange(result.ObservedAt, DateTimeOffset.UtcNow.AddSeconds(-2), DateTimeOffset.UtcNow);
    }

    [Fact(Timeout = 2000)]
    public async Task UnresolvedAssociationDoesNotQueryAnUnrelatedTransport()
    {
        var api = new FakeDeviceApi { RadioQuery = () => Task.FromResult<IReadOnlyList<RadioSample>>([new(RadioKind.Bluetooth, RadioState.Off)]) };
        int transportCalls = 0;
        api.ConnectionQuery = _ => { transportCalls++; return Task.FromResult<BluetoothConnectionStatus?>(null); };
        var pending = new WindowsControllerProbe(api, (_, _, _) => null).InspectAsync(Target, default);
        api.Time.Advance(TimeSpan.FromSeconds(5));
        var result = await pending;
        Assert.Equal(0, transportCalls);
        Assert.False(result.AssociationResolved);
        Assert.Null(result.Paired);
        Assert.Null(result.Connected);
        Assert.False(result.HidPresent);
        Assert.Null(result.HidHealthy);
        Assert.Equal(["Bluetooth radio is off or disabled.", "No association endpoint resolved; pairing state is unknown.", SnapshotNote], result.Notes);
    }
}
