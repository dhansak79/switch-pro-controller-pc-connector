using ProConReconnect.Core;

namespace ProConReconnect.Windows.Tests;

public sealed class EndpointDiscoveryTests
{
    private static readonly BluetoothAddress Target = BluetoothAddress.Parse("A1B2C3D41234");

    [Fact(Timeout = 2000)]
    public async Task ArrivalOfTheExactTargetEndsDiscoveryEarlyAndReleasesSubscriptions()
    {
        var api = new FakeDeviceApi();
        var device = FakeDevice.At(Target.Value);
        api.Watcher.Starting = () => { api.Watcher.Add(device); api.Watcher.Complete(); };
        var pending = Read(api, Target);
        Assert.True(pending.IsCompleted);
        var result = await pending;
        Assert.Same(device, Assert.Single(result.Endpoints));
        Assert.True(result.Complete);
        Assert.Equal(1, api.Watcher.Starts);
        Assert.Equal(1, api.Watcher.Stops);
        Assert.Equal(0, api.Watcher.Subscriptions);
        Assert.Equal("System.Devices.Aep.ProtocolId:=\"{e0cbf06c-cd8b-4647-bb8a-263b43f0f974}\"", api.WatcherSelector);
        Assert.Equal(["System.Devices.Aep.DeviceAddress"], api.WatcherProperties!);
    }

    [Fact(Timeout = 2000)]
    public async Task IncompleteEnumerationKeepsItsWindowAndIgnoresOtherAddresses()
    {
        var api = new FakeDeviceApi();
        api.Watcher.Starting = () => api.Watcher.Add(FakeDevice.At("E1F2A3B41234"));
        var pending = Read(api, Target);
        Assert.False(pending.IsCompleted);
        api.Time.Advance(TimeSpan.FromSeconds(10));
        var result = await pending;
        Assert.False(result.Complete);
        Assert.Single(result.Endpoints);
        Assert.Equal(0, api.Watcher.Subscriptions);
    }

    [Fact(Timeout = 2000)]
    public async Task DiscoveryWithoutATargetRunsForTheFullWindow()
    {
        var api = new FakeDeviceApi();
        api.Watcher.Starting = () => api.Watcher.Add(FakeDevice.At(Target.Value));
        var pending = Read(api, null);
        Assert.False(pending.IsCompleted);
        api.Time.Advance(TimeSpan.FromSeconds(10));
        Assert.Single((await pending).Endpoints);
    }

    [Fact(Timeout = 2000)]
    public async Task UpdateCanResolveTheTargetAndUnknownUpdatesAreIgnored()
    {
        var api = new FakeDeviceApi();
        var device = FakeDevice.At("E1F2A3B41234");
        device.Apply = value => device.Values["System.Devices.Aep.DeviceAddress"] = value;
        api.Watcher.Starting = () =>
        {
            api.Watcher.Update("not-enumerated", "ignored");
            api.Watcher.Add(device);
            api.Watcher.Update(device.Id, Target.Value);
        };
        var pending = Read(api, Target);
        Assert.True(pending.IsCompleted);
        Assert.Equal(Target, EndpointDiscovery.AddressOf(Assert.Single((await pending).Endpoints)));
        Assert.Equal([Target.Value], device.Updates);
    }

    [Fact(Timeout = 2000)]
    public async Task RemovedDevicesAreNotReturned()
    {
        var api = new FakeDeviceApi();
        api.Watcher.Starting = () =>
        {
            api.Watcher.Add(FakeDevice.At(Target.Value));
            api.Watcher.Remove(Target.Value);
        };
        var pending = Read(api, null);
        api.Time.Advance(TimeSpan.FromSeconds(10));
        Assert.Empty((await pending).Endpoints);
    }

    [Fact(Timeout = 2000)]
    public async Task UnexpectedWatcherStopIsNotSuccessfulDiscovery()
    {
        var api = new FakeDeviceApi();
        api.Watcher.Starting = api.Watcher.UnexpectedStop;
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => Read(api, null));
        Assert.Equal("Bluetooth discovery watcher stopped unexpectedly.", error.Message);
        Assert.Equal(0, api.Watcher.Stops);
        Assert.Equal(0, api.Watcher.Subscriptions);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CancellationStopsAnActiveWatcherRegardlessOfEnumerationCompletion(bool enumerationComplete)
    {
        var api = new FakeDeviceApi();
        using var cancellation = new CancellationTokenSource();
        api.Watcher.Starting = () => { if (enumerationComplete) api.Watcher.Complete(); cancellation.Cancel(); };
        await Assert.ThrowsAsync<OperationCanceledException>(() => EndpointDiscovery.ReadAsync(
            new(api, TimeSpan.FromSeconds(10), null) { Clock = api.Time }, cancellation.Token));
        Assert.Equal(1, api.Watcher.Stops);
        Assert.Equal(0, api.Watcher.Subscriptions);
    }

    [Fact(Timeout = 2000)]
    public async Task AWatcherThatDoesNotConfirmStopTimesOut()
    {
        var api = new FakeDeviceApi();
        api.Watcher.SignalsStop = false;
        api.Watcher.Starting = () => api.Watcher.Add(FakeDevice.At(Target.Value));
        var pending = Read(api, Target);
        api.Time.Advance(TimeSpan.FromSeconds(5));
        await Assert.ThrowsAsync<TimeoutException>(() => pending);
        Assert.Equal(0, api.Watcher.Subscriptions);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("not-an-address")]
    [InlineData("000000000000")]
    public void MissingOrInvalidAddressIsNotAnIdentity(string? value)
    {
        var device = new FakeDevice();
        if (value is not null) device.Values.Add("System.Devices.Aep.DeviceAddress", value);
        Assert.Null(EndpointDiscovery.AddressOf(device));
    }

    [Fact]
    public void AddressPropertyMustActuallyBeText()
    {
        var device = new FakeDevice();
        device.Values.Add("System.Devices.Aep.DeviceAddress", 17);
        Assert.Null(EndpointDiscovery.AddressOf(device));
    }

    private static Task<EndpointSnapshot> Read(FakeDeviceApi api, BluetoothAddress? target) =>
        EndpointDiscovery.ReadAsync(new(api, TimeSpan.FromSeconds(10), target) { Clock = api.Time }, default);
}
