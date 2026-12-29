using ProConReconnect.Core;
using ProConReconnect.Windows;

namespace ProConReconnect.Windows.Tests;

public sealed class HidSnapshotTests
{
    [Fact]
    public void CompleteEmptyEnumerationMeansAbsent()
    {
        var snapshot = new HidSnapshot([], []);
        Assert.False(snapshot.Present);
        Assert.Null(snapshot.Healthy);
    }

    [Fact]
    public void IncompleteEnumerationDoesNotProveAbsence()
    {
        var snapshot = new HidSnapshot([], ["Access denied"]);
        Assert.Null(snapshot.Present);
        Assert.Null(snapshot.Healthy);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    [InlineData(null)]
    public void PresentInterfaceKeepsItsIndependentHealth(bool? healthy)
    {
        var snapshot = new HidSnapshot([Match(healthy)], []);
        Assert.True(snapshot.Present);
        Assert.Equal(healthy, snapshot.Healthy);
    }

    [Fact]
    public void OneHealthyCollectionIsSufficient()
    {
        var snapshot = new HidSnapshot([Match(false), Match(null), Match(true)], ["Another collection was inaccessible"]);
        Assert.True(snapshot.Present);
        Assert.True(snapshot.Healthy);
    }

    [Fact]
    public void UnknownCollectionPreventsAnAllFailedConclusion()
    {
        var snapshot = new HidSnapshot([Match(false), Match(null)], []);
        Assert.Null(snapshot.Healthy);
    }

    private static NativeHid.Match Match(bool? healthy) =>
        new(BluetoothAddress.Parse("A1B2C3D41234"), new(true, healthy, null));
}
