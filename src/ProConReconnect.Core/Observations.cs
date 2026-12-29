namespace ProConReconnect.Core;

public enum ConnectionState
{
    Unknown,
    RadioUnavailable,
    Unpaired,
    PairedIdle,
    ConnectedHidMissing,
    HidAvailable
}

public sealed record HidObservation(bool Present, bool? Healthy, int? ProblemCode);

public sealed record DeviceSnapshot(
    DateTimeOffset ObservedAt,
    string Device,
    bool? RadioAvailable,
    bool AssociationResolved,
    bool? Paired,
    bool? Connected,
    bool? HidPresent,
    bool? HidHealthy,
    IReadOnlyList<HidObservation> Hid,
    IReadOnlyList<string> Notes)
{
    public bool InputVerified => false;
    public ConnectionState State => StateClassifier.Classify(this);
}

public static class StateClassifier
{
    public static ConnectionState Classify(DeviceSnapshot snapshot)
    {
        if (snapshot.RadioAvailable == false) return ConnectionState.RadioUnavailable;
        if (!HasAssociationEvidence(snapshot)) return ConnectionState.Unknown;
        if (snapshot.Paired == false)
            return snapshot.Connected == true ? ConnectionState.Unknown : ConnectionState.Unpaired;
        if (snapshot.Connected == false) return ConnectionState.PairedIdle;
        if (snapshot.Connected != true) return ConnectionState.Unknown;
        return ClassifyHid(snapshot);
    }

    private static bool HasAssociationEvidence(DeviceSnapshot snapshot) =>
        snapshot.RadioAvailable == true && snapshot.AssociationResolved && snapshot.Paired is not null;

    private static ConnectionState ClassifyHid(DeviceSnapshot snapshot)
    {
        if (snapshot.HidPresent == true && snapshot.HidHealthy == true) return ConnectionState.HidAvailable;
        if (snapshot.HidPresent == false || snapshot.HidHealthy == false) return ConnectionState.ConnectedHidMissing;
        return ConnectionState.Unknown;
    }
}

public sealed record DeviceCandidate(
    BluetoothAddress Address, string Name, bool Paired, bool CanPair, bool IdentityCorroborated);

public sealed record DiscoverySnapshot(IReadOnlyList<DeviceCandidate> Devices, bool EnumerationCompleted, IReadOnlyList<string> Notes);

public interface IControllerProbe
{
    Task<DiscoverySnapshot> DiscoverAsync(bool includeUnpaired, TimeSpan duration, CancellationToken cancellationToken);
    Task<DeviceSnapshot> InspectAsync(BluetoothAddress address, CancellationToken cancellationToken);
}
