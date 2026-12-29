using ProConReconnect.Core;

namespace ProConReconnect.Windows;

public sealed class WindowsControllerProbe : IControllerProbe
{
    private readonly IDeviceApi api;
    private readonly Func<string, string, BluetoothAddress?, NativeHid.Match?> inspect;

    public WindowsControllerProbe() : this(new WinRtDeviceApi(), NativeHid.Inspect) { }

    internal WindowsControllerProbe(IDeviceApi api, Func<string, string, BluetoothAddress?, NativeHid.Match?> inspect)
    {
        this.api = api;
        this.inspect = inspect;
    }
    public async Task<DiscoverySnapshot> DiscoverAsync(bool includeUnpaired, TimeSpan duration, CancellationToken cancellationToken)
    {
        var radio = await BluetoothObservation.RadioAsync(api, cancellationToken);
        if (radio.Value != true)
            throw new InvalidOperationException("Discovery requires one accessible, enabled Bluetooth radio. Multiple radios are unsupported in this spike.");
        var capture = await EndpointDiscovery.ReadAsync(new(api, duration, null) { Clock = api.Clock }, cancellationToken);
        var hid = await HidProbe.ReadAsync(new(api, null, inspect), cancellationToken);
        var notes = hid.Notes.ToList();
        if (!capture.Complete) notes.Add("Discovery window ended before initial enumeration completed; the device list may be incomplete.");
        var candidates = capture.Endpoints.Select(e => Candidate(e, hid))
            .OfType<DeviceCandidate>().Where(c => includeUnpaired || c.Paired)
            .OrderBy(c => c.Address.Value, StringComparer.Ordinal).ToArray();
        return new(candidates, capture.Complete, notes);
    }

    public async Task<DeviceSnapshot> InspectAsync(BluetoothAddress address, CancellationToken cancellationToken)
    {
        var radio = await BluetoothObservation.RadioAsync(api, cancellationToken);
        var association = await BluetoothObservation.AssociationAsync(api, address, cancellationToken);
        var transport = association.Resolved
            ? await BluetoothObservation.TransportAsync(api, address, cancellationToken)
            : new BooleanObservation(null, null);
        var hid = await HidProbe.ReadAsync(new(api, address, inspect), cancellationToken);
        var notes = new[] { radio.Note, association.Note, transport.Note }.OfType<string>().ToList();
        notes.AddRange(hid.Notes);
        notes.Add("Snapshot only: event history, wake-attempt detection and functional input verification are not implemented.");
        return new(DateTimeOffset.UtcNow, address.Masked, radio.Value, association.Resolved, association.Paired,
            transport.Value, hid.Present, hid.Healthy, hid.Matches.Select(m => m.Observation).ToArray(), notes);
    }

    private static DeviceCandidate? Candidate(IDeviceView endpoint, HidSnapshot hid)
    {
        if (EndpointDiscovery.AddressOf(endpoint) is not { } address) return null;
        return new(address, endpoint.Name, endpoint.IsPaired, endpoint.CanPair,
            hid.Matches.Any(h => h.Address == address));
    }
}
