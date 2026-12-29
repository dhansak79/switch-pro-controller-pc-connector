using ProConReconnect.Core;

namespace ProConReconnect.Windows.Tests;

public sealed class HidProbeTests
{
    private static readonly BluetoothAddress Target = BluetoothAddress.Parse("A1B2C3D41234");

    [Fact(Timeout = 2000)]
    public async Task InterfacesAreCorrelatedUsingTheirInstanceIdAndExactTarget()
    {
        var api = WithInterfaces();
        var result = await HidProbe.ReadAsync(new(api, Target, (id, path, target) =>
        {
            Assert.Equal("hid-instance", id);
            Assert.Equal("device-interface", path);
            Assert.Equal(Target, target);
            return new(Target, new(true, true, 0));
        }), default);
        Assert.Equal(Target, Assert.Single(result.Matches).Address);
        Assert.Empty(result.Notes);
        Assert.Equal("System.Devices.InterfaceClassGuid:=\"{4d1e55b2-f16f-11cf-88cb-001111000030}\" AND System.Devices.InterfaceEnabled:=System.StructuredQueryType.Boolean#True", api.InterfaceSelector);
        Assert.Equal(["System.Devices.DeviceInstanceId"], api.InterfaceProperties!);
    }

    [Fact(Timeout = 2000)]
    public async Task UnrelatedHidInterfacesAreExcluded()
    {
        var api = WithInterfaces();
        var result = await HidProbe.ReadAsync(new(api, null, (_, _, target) =>
        {
            Assert.Null(target);
            return null;
        }), default);
        Assert.Empty(result.Matches);
        Assert.Empty(result.Notes);
        Assert.False(result.Present);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task MissingAndNonTextInstanceIdsLeaveEnumerationIncomplete(bool wrongType)
    {
        var api = new FakeDeviceApi();
        var item = new FakeDevice();
        if (wrongType) item.Values.Add("System.Devices.DeviceInstanceId", 23);
        api.InterfaceQuery = () => Task.FromResult<IReadOnlyList<IDeviceView>>([item]);
        var result = await HidProbe.ReadAsync(new(api, Target, (_, _, _) => throw new Exception("Unexpected inspection")), default);
        Assert.Empty(result.Matches);
        Assert.Equal("A HID interface lacked its device instance ID; HID enumeration is incomplete.", Assert.Single(result.Notes));
        Assert.Null(result.Present);
    }

    [Fact(Timeout = 2000)]
    public async Task PerInterfaceFailuresAreDeduplicatedWithoutPrivateData()
    {
        var api = WithInterfaces();
        var first = (await api.InterfaceQuery())[0];
        api.InterfaceQuery = () => Task.FromResult<IReadOnlyList<IDeviceView>>([first, first]);
        var result = await HidProbe.ReadAsync(new(api, Target, (_, _, _) => throw new IOException("A1B2C3D41234")), default);
        Assert.Empty(result.Matches);
        Assert.Equal("HID inspection (enumeration incomplete): IOException, HRESULT 0x80131620.", Assert.Single(result.Notes));
    }

    [Fact(Timeout = 2000)]
    public async Task EnumerationFailuresRemainUnknown()
    {
        var api = new FakeDeviceApi { InterfaceQuery = () => throw new IOException() };
        var result = await HidProbe.ReadAsync(new(api, Target, (_, _, _) => null), default);
        Assert.Equal("HID enumeration: IOException, HRESULT 0x80131620.", Assert.Single(result.Notes));
        Assert.Null(result.Present);
    }

    [Fact(Timeout = 2000)]
    public async Task UnresponsiveEnumerationIsBounded()
    {
        var api = new FakeDeviceApi { InterfaceQuery = () => new TaskCompletionSource<IReadOnlyList<IDeviceView>>().Task };
        var pending = HidProbe.ReadAsync(new(api, Target, (_, _, _) => null), default);
        api.Time.Advance(TimeSpan.FromSeconds(15));
        Assert.Equal("HID enumeration: TimeoutException, HRESULT 0x80131505.", Assert.Single((await pending).Notes));
    }

    [Fact(Timeout = 2000)]
    public async Task CancellationFromTheInspectorIsPropagated()
    {
        await Assert.ThrowsAsync<OperationCanceledException>(() => HidProbe.ReadAsync(
            new(WithInterfaces(), Target, (_, _, _) => throw new OperationCanceledException()), default));
    }

    [Fact(Timeout = 2000)]
    public async Task CancellationFromEnumerationIsPropagated()
    {
        var api = new FakeDeviceApi { InterfaceQuery = () => throw new OperationCanceledException() };
        await Assert.ThrowsAsync<OperationCanceledException>(() => HidProbe.ReadAsync(new(api, Target, (_, _, _) => null), default));
    }

    [Fact(Timeout = 2000)]
    public async Task CancellationBetweenInterfacesStopsFurtherInspection()
    {
        var api = WithInterfaces();
        var first = (await api.InterfaceQuery())[0];
        api.InterfaceQuery = () => Task.FromResult<IReadOnlyList<IDeviceView>>([first, first]);
        using var cancellation = new CancellationTokenSource();
        int inspections = 0;
        await Assert.ThrowsAsync<OperationCanceledException>(() => HidProbe.ReadAsync(new(api, Target, (_, _, _) =>
        {
            inspections++;
            cancellation.Cancel();
            return null;
        }), cancellation.Token));
        Assert.Equal(1, inspections);
    }

    private static FakeDeviceApi WithInterfaces()
    {
        var item = new FakeDevice();
        item.Values.Add("System.Devices.DeviceInstanceId", "hid-instance");
        return new() { InterfaceQuery = () => Task.FromResult<IReadOnlyList<IDeviceView>>([item]) };
    }
}
