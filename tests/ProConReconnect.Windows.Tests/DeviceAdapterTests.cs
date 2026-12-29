using Windows.Devices.Bluetooth;

namespace ProConReconnect.Windows.Tests;

public sealed class DeviceAdapterTests
{
    [Fact]
    public void DeviceViewForwardsMetadataAndUpdates()
    {
        var values = new Dictionary<string, object> { ["address"] = "A1B2C3D41234" };
        bool paired = true;
        var view = new DeviceView<bool>(new(() => "id", () => "name", () => values, () => paired, () => !paired), value => paired = value);
        Assert.Equal("id", view.Id);
        Assert.Equal("name", view.Name);
        Assert.Same(values, view.Properties);
        Assert.True(view.IsPaired);
        Assert.False(view.CanPair);
        view.Update(false);
        Assert.False(view.IsPaired);
        Assert.True(view.CanPair);
    }

    [Fact]
    public void SubscriptionsAttachAndDetachTheSameHandler()
    {
        Action? listener = null;
        int calls = 0;
        Action handler = () => calls++;
        var subscription = new EventSubscription<Action>(value => listener += value, value => listener -= value, handler);
        listener?.Invoke();
        Assert.Equal(1, calls);
        subscription.Dispose();
        Assert.Null(listener);
    }

    [Theory]
    [InlineData(BluetoothConnectionStatus.Connected)]
    [InlineData(BluetoothConnectionStatus.Disconnected)]
    public async Task BluetoothObjectIsDisposedAfterReadingItsStatus(BluetoothConnectionStatus status)
    {
        var owner = new DeviceOwner();
        var result = await WinRtDeviceApi.ReadConnectionAsync(Task.FromResult<DeviceOwner?>(owner), value =>
        {
            Assert.Same(owner, value);
            Assert.False(owner.Disposed);
            return status;
        });
        Assert.Equal(status, result);
        Assert.True(owner.Disposed);
    }

    [Fact(Timeout = 2000)]
    public async Task MissingBluetoothObjectDoesNotInvokeTheStatusReader()
    {
        Assert.Null(await WinRtDeviceApi.ReadConnectionAsync(Task.FromResult<DeviceOwner?>(null), _ => throw new Exception("Unexpected status read")));
    }

    [Fact(Timeout = 2000)]
    public async Task BluetoothObjectIsDisposedWhenReadingStatusFails()
    {
        var owner = new DeviceOwner();
        await Assert.ThrowsAsync<IOException>(() => WinRtDeviceApi.ReadConnectionAsync(Task.FromResult<DeviceOwner?>(owner), _ => throw new IOException()));
        Assert.True(owner.Disposed);
    }

    [Fact]
    public void RealApiUsesTheSystemClock() => Assert.Same(TimeProvider.System, new WinRtDeviceApi().Clock);

    private sealed class DeviceOwner : IDisposable
    {
        internal bool Disposed { get; private set; }
        public void Dispose() => Disposed = true;
    }
}
