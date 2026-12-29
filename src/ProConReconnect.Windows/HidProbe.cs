using ProConReconnect.Core;
using Windows.Devices.Enumeration;

namespace ProConReconnect.Windows;

internal sealed record HidSnapshot(IReadOnlyList<NativeHid.Match> Matches, IReadOnlyList<string> Notes)
{
    internal bool? Present => Matches.Count > 0 ? true : Notes.Count == 0 ? false : null;
    internal bool? Healthy => AggregateHealth();

    private bool? AggregateHealth()
    {
        if (Matches.Count == 0) return null;
        if (Matches.Any(h => h.Observation.Healthy == true)) return true;
        return Matches.All(h => h.Observation.Healthy == false) ? false : null;
    }
}

internal static class HidProbe
{
    private const string Selector = "System.Devices.InterfaceClassGuid:=\"{4d1e55b2-f16f-11cf-88cb-001111000030}\" AND System.Devices.InterfaceEnabled:=System.StructuredQueryType.Boolean#True";

    internal static async Task<HidSnapshot> ReadAsync(HidRequest request, CancellationToken cancellationToken)
    {
        var matches = new List<NativeHid.Match>();
        var notes = new List<string>();
        try
        {
            var interfaces = await request.Api.InterfacesAsync(Selector, ["System.Devices.DeviceInstanceId"])
                .WaitAsync(BluetoothObservation.ApiTimeout, request.Api.Clock, cancellationToken);
            foreach (var item in interfaces)
            {
                cancellationToken.ThrowIfCancellationRequested();
                Inspect(item, request, matches, notes);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException) { notes.Add(BluetoothObservation.Failure("HID enumeration", ex)); }
        return new(matches, notes.Distinct().ToArray());
    }

    private static void Inspect(IDeviceView item, HidRequest request, List<NativeHid.Match> matches, List<string> notes)
    {
        try
        {
            if (!item.Properties.TryGetValue("System.Devices.DeviceInstanceId", out var value) || value is not string id)
            {
                notes.Add("A HID interface lacked its device instance ID; HID enumeration is incomplete.");
                return;
            }
            if (request.Inspect(id, item.Id, request.Address) is { } match) matches.Add(match);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            notes.Add(BluetoothObservation.Failure("HID inspection (enumeration incomplete)", ex));
        }
    }
}

internal sealed record HidRequest(IDeviceApi Api, BluetoothAddress? Address,
    Func<string, string, BluetoothAddress?, NativeHid.Match?> Inspect);
