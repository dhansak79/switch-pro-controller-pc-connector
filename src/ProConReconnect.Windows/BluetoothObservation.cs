using ProConReconnect.Core;
using Windows.Devices.Bluetooth;
using Windows.Devices.Radios;

namespace ProConReconnect.Windows;

internal sealed record BooleanObservation(bool? Value, string? Note);
internal sealed record AssociationObservation(bool Resolved, bool? Paired, string? Note);

internal static class BluetoothObservation
{
    internal static readonly TimeSpan ApiTimeout = TimeSpan.FromSeconds(15);

    internal static async Task<BooleanObservation> RadioAsync(IDeviceApi api, CancellationToken cancellationToken)
    {
        try
        {
            var radios = (await api.RadiosAsync().WaitAsync(ApiTimeout, api.Clock, cancellationToken))
                .Where(r => r.Kind == RadioKind.Bluetooth).ToArray();
            if (radios.Length == 0) return new(false, "No accessible Bluetooth radio was enumerated.");
            if (radios.Length != 1) return new(null, "Multiple Bluetooth radios are unsupported; no adapter was selected.");
            return RadioStateObservation(radios[0].State);
        }
        catch (Exception ex) when (ex is not OperationCanceledException) { return new(null, Failure("Radio enumeration", ex)); }
    }

    private static BooleanObservation RadioStateObservation(RadioState state) => state switch
    {
        RadioState.On => new(true, null),
        RadioState.Off or RadioState.Disabled => new(false, "Bluetooth radio is off or disabled."),
        _ => new(null, "Bluetooth radio state is unknown.")
    };

    internal static async Task<AssociationObservation> AssociationAsync(IDeviceApi api, BluetoothAddress address, CancellationToken cancellationToken)
    {
        try
        {
            var capture = await EndpointDiscovery.ReadAsync(new(api, TimeSpan.FromSeconds(5), address) { Clock = api.Clock }, cancellationToken);
            var matches = capture.Endpoints.Where(e => EndpointDiscovery.AddressOf(e) == address).ToArray();
            if (matches.Length == 1) return new(true, matches[0].IsPaired, null);
            string note = matches.Length == 0 ? "No association endpoint resolved; pairing state is unknown."
                : "Multiple association endpoints matched; pairing state is ambiguous.";
            return new(false, null, note);
        }
        catch (Exception ex) when (ex is not OperationCanceledException) { return new(false, null, Failure("Association enumeration", ex)); }
    }

    internal static async Task<BooleanObservation> TransportAsync(IDeviceApi api, BluetoothAddress address, CancellationToken cancellationToken)
    {
        try
        {
            var status = await api.ConnectionAsync(Convert.ToUInt64(address.Value, 16)).WaitAsync(ApiTimeout, api.Clock, cancellationToken);
            return status is null ? new(null, "Bluetooth device access returned no object; transport state is unknown.")
                : new(status == BluetoothConnectionStatus.Connected, null);
        }
        catch (Exception ex) when (ex is not OperationCanceledException) { return new(null, Failure("Bluetooth transport observation", ex)); }
    }

    internal static string Failure(string operation, Exception exception) =>
        $"{operation}: {exception.GetType().Name}, HRESULT 0x{exception.HResult:X8}.";
}
