using ProConReconnect.Core;

namespace ProConReconnect.Core.Tests;

public sealed class ConnectionStateTests
{
    [Fact]
    public void IndependentEvidenceDeterminesConnectionState()
    {
        var baseline = new DeviceSnapshot(DateTimeOffset.UtcNow, "**:**:**:**:12:34", true,
            true, true, false, false, null, [], []);
        var cases = new (string Name, DeviceSnapshot Snapshot, ConnectionState Expected)[]
        {
            ("Powered off is normal idle", baseline, ConnectionState.PairedIdle),
            ("Stale HID does not imply live Bluetooth", baseline with { HidPresent = true, HidHealthy = true }, ConnectionState.PairedIdle),
            ("Corroborated connection establishes HID availability", baseline with { Connected = true, HidPresent = true, HidHealthy = true }, ConnectionState.HidAvailable),
            ("Connected without HID does not claim availability", baseline with { Connected = true }, ConnectionState.ConnectedHidMissing),
            ("Unknown HID is not absence", baseline with { Connected = true, HidPresent = null }, ConnectionState.Unknown),
            ("Present HID with unknown status is inconclusive", baseline with { Connected = true, HidPresent = true }, ConnectionState.Unknown),
            ("Failed HID is not available", baseline with { Connected = true, HidPresent = true, HidHealthy = false }, ConnectionState.ConnectedHidMissing),
            ("Radio off takes precedence", baseline with { RadioAvailable = false, Connected = true, HidPresent = true, HidHealthy = true }, ConnectionState.RadioUnavailable),
            ("Radio access failure is unknown", baseline with { RadioAvailable = null }, ConnectionState.Unknown),
            ("Unresolved association is unknown", baseline with { AssociationResolved = false }, ConnectionState.Unknown),
            ("Unknown pairing is not unpaired", baseline with { Paired = null }, ConnectionState.Unknown),
            ("Unknown transport is not disconnected", baseline with { Connected = null, HidPresent = true, HidHealthy = true }, ConnectionState.Unknown),
            ("Explicit unpaired observation", baseline with { Paired = false }, ConnectionState.Unpaired),
            ("Contradictory unpaired connection is unknown", baseline with { Paired = false, Connected = true }, ConnectionState.Unknown)
        };
        foreach (var item in cases)
        {
            Equal(item.Expected, item.Snapshot.State, item.Name);
            Equal(false, item.Snapshot.InputVerified, "A snapshot never claims functional input verification");
        }

    }

    private static void Equal<T>(T expected, T actual, string name)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
            throw new Exception($"{name}: expected {expected}, got {actual}.");
    }
}
