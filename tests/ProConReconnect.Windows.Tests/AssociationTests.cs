using ProConReconnect.Core;

namespace ProConReconnect.Windows.Tests;

public sealed class AssociationTests
{
    private static readonly BluetoothAddress Target = BluetoothAddress.Parse("A1B2C3D41234");

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task PairingIsReadOnlyFromTheExactAssociation(bool paired)
    {
        var api = new FakeDeviceApi();
        var device = FakeDevice.At(Target.Value);
        device.IsPaired = paired;
        api.Watcher.Starting = () => api.Watcher.Add(device);
        Assert.Equal(new(true, paired, null), await BluetoothObservation.AssociationAsync(api, Target, default));
    }

    [Fact(Timeout = 2000)]
    public async Task NoMatchingAssociationLeavesPairingUnknown()
    {
        var api = new FakeDeviceApi();
        api.Watcher.Starting = () => api.Watcher.Add(FakeDevice.At("E1F2A3B41234"));
        var pending = BluetoothObservation.AssociationAsync(api, Target, default);
        api.Time.Advance(TimeSpan.FromSeconds(5));
        Assert.Equal(new(false, null, "No association endpoint resolved; pairing state is unknown."), await pending);
    }

    [Fact(Timeout = 2000)]
    public async Task DuplicateAddressAssociationsAreAmbiguous()
    {
        var api = new FakeDeviceApi();
        var second = new FakeDevice { Id = "different-endpoint" };
        second.Values.Add("System.Devices.Aep.DeviceAddress", Target.Value);
        api.Watcher.Starting = () => { api.Watcher.Add(FakeDevice.At(Target.Value)); api.Watcher.Add(second); };
        Assert.Equal(new(false, null, "Multiple association endpoints matched; pairing state is ambiguous."),
            await BluetoothObservation.AssociationAsync(api, Target, default));
    }

    [Fact(Timeout = 2000)]
    public async Task EnumerationFailurePreservesUnknownPairing()
    {
        var api = new FakeDeviceApi();
        api.Watcher.Starting = () => throw new IOException("private");
        Assert.Equal(new(false, null, "Association enumeration: IOException, HRESULT 0x80131620."),
            await BluetoothObservation.AssociationAsync(api, Target, default));
    }

    [Fact(Timeout = 2000)]
    public async Task CancellationDoesNotBecomeAnUnknownSnapshot()
    {
        var api = new FakeDeviceApi();
        api.Watcher.Starting = () => throw new OperationCanceledException();
        await Assert.ThrowsAsync<OperationCanceledException>(() => BluetoothObservation.AssociationAsync(api, Target, default));
    }
}
