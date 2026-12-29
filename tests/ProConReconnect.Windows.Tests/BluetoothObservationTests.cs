using ProConReconnect.Core;
using Windows.Devices.Bluetooth;
using Windows.Devices.Radios;

namespace ProConReconnect.Windows.Tests;

public sealed class BluetoothObservationTests
{
    [Theory]
    [InlineData(RadioState.On, true, null)]
    [InlineData(RadioState.Off, false, "Bluetooth radio is off or disabled.")]
    [InlineData(RadioState.Disabled, false, "Bluetooth radio is off or disabled.")]
    [InlineData(RadioState.Unknown, null, "Bluetooth radio state is unknown.")]
    public async Task RadioStateIsReportedIndependently(RadioState state, bool? expected, string? note)
    {
        var api = new FakeDeviceApi { RadioQuery = () => Task.FromResult<IReadOnlyList<RadioSample>>([new(RadioKind.Bluetooth, state)]) };
        var result = await BluetoothObservation.RadioAsync(api, default);
        Assert.Equal(expected, result.Value);
        Assert.Equal(note, result.Note);
    }

    [Fact(Timeout = 2000)]
    public async Task OtherRadioKindsCannotEstablishBluetoothAvailability()
    {
        var api = new FakeDeviceApi { RadioQuery = () => Task.FromResult<IReadOnlyList<RadioSample>>([new(RadioKind.WiFi, RadioState.On)]) };
        Assert.Equal(new(false, "No accessible Bluetooth radio was enumerated."), await BluetoothObservation.RadioAsync(api, default));
    }

    [Fact(Timeout = 2000)]
    public async Task MultipleBluetoothRadiosRemainAmbiguous()
    {
        var api = new FakeDeviceApi { RadioQuery = () => Task.FromResult<IReadOnlyList<RadioSample>>(
            [new(RadioKind.Bluetooth, RadioState.On), new(RadioKind.Bluetooth, RadioState.Off)]) };
        Assert.Equal(new(null, "Multiple Bluetooth radios are unsupported; no adapter was selected."), await BluetoothObservation.RadioAsync(api, default));
    }

    [Fact(Timeout = 2000)]
    public async Task RadioApiFailureIsUnknownAndDoesNotExposeDeviceData()
    {
        var api = new FakeDeviceApi { RadioQuery = () => throw new IOException("private address A1B2C3D41234") };
        Assert.Equal(new(null, "Radio enumeration: IOException, HRESULT 0x80131620."), await BluetoothObservation.RadioAsync(api, default));
    }

    [Fact(Timeout = 2000)]
    public async Task RadioOperationIsBoundedByTheClock()
    {
        var api = new FakeDeviceApi { RadioQuery = () => new TaskCompletionSource<IReadOnlyList<RadioSample>>().Task };
        var pending = BluetoothObservation.RadioAsync(api, default);
        api.Time.Advance(TimeSpan.FromSeconds(15));
        var result = await pending;
        Assert.Null(result.Value);
        Assert.Equal("Radio enumeration: TimeoutException, HRESULT 0x80131505.", result.Note);
    }

    [Fact(Timeout = 2000)]
    public async Task RadioCancellationIsPropagated()
    {
        var api = new FakeDeviceApi { RadioQuery = () => throw new OperationCanceledException() };
        await Assert.ThrowsAsync<OperationCanceledException>(() => BluetoothObservation.RadioAsync(api, default));
    }

    [Theory]
    [InlineData(BluetoothConnectionStatus.Connected, true)]
    [InlineData(BluetoothConnectionStatus.Disconnected, false)]
    [InlineData(null, null)]
    public async Task TransportUsesTheExactAddressAndKeepsUnknownDistinct(BluetoothConnectionStatus? status, bool? expected)
    {
        var api = new FakeDeviceApi { ConnectionQuery = address =>
        {
            Assert.Equal(0xA1B2C3D41234UL, address);
            return Task.FromResult(status);
        } };
        var result = await BluetoothObservation.TransportAsync(api, BluetoothAddress.Parse("A1B2C3D41234"), default);
        Assert.Equal(expected, result.Value);
        Assert.Equal(status is null ? "Bluetooth device access returned no object; transport state is unknown." : null, result.Note);
    }

    [Fact(Timeout = 2000)]
    public async Task TransportFailuresDoNotBecomeDisconnection()
    {
        var api = new FakeDeviceApi { ConnectionQuery = _ => throw new IOException() };
        var result = await BluetoothObservation.TransportAsync(api, BluetoothAddress.Parse("A1B2C3D41234"), default);
        Assert.Equal(new(null, "Bluetooth transport observation: IOException, HRESULT 0x80131620."), result);
    }

    [Fact(Timeout = 2000)]
    public async Task TransportCancellationIsPropagated()
    {
        var api = new FakeDeviceApi { ConnectionQuery = _ => throw new OperationCanceledException() };
        await Assert.ThrowsAsync<OperationCanceledException>(() => BluetoothObservation.TransportAsync(api, BluetoothAddress.Parse("A1B2C3D41234"), default));
    }
}
