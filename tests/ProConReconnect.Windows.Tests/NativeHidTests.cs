using System.ComponentModel;
using ProConReconnect.Core;

namespace ProConReconnect.Windows.Tests;

public sealed class NativeHidTests
{
    private static readonly BluetoothAddress Target = BluetoothAddress.Parse("A1B2C3D41234");

    [Theory]
    [InlineData((ushort)4)]
    [InlineData((ushort)5)]
    public void AMatchingJoystickOrGamepadIsPresentAndItsMetadataHandleIsClosed(ushort usage)
    {
        var fixture = new NativeHidFixture { Usage = usage };
        var match = NativeHid.Inspect(fixture.Api, "hid-instance", "interface-path", Target);
        Assert.Equal(Target, match!.Address);
        Assert.Equal(new(true, true, 0), match.Observation);
        Assert.Equal("interface-path", fixture.OpenedPath);
        Assert.True(fixture.Handle!.IsClosed);
        Assert.Equal(1, fixture.Frees);
        Assert.Equal(1U, fixture.StatusNode);
    }

    [Fact]
    public void AnUnscopedInspectionStillRequiresBluetoothAncestry()
    {
        var fixture = new NativeHidFixture();
        Assert.Equal(Target, NativeHid.Inspect(fixture.Api, "hid-instance", "path", null)!.Address);
        fixture.Nodes[0] = @"USB\VID_057E&PID_2009";
        Assert.Null(NativeHid.Inspect(fixture.Api, "hid-instance", "path", null));
    }

    [Fact]
    public void AncestryTraversalDoesNotReplaceTheHidNodeForHealthChecks()
    {
        var fixture = new NativeHidFixture();
        fixture.Nodes.Insert(0, @"HID\gamepad");
        Assert.NotNull(NativeHid.Inspect(fixture.Api, "hid-instance", "path", Target));
        Assert.Equal(2, fixture.IdReads);
        Assert.Equal(1U, fixture.StatusNode);
    }

    [Fact]
    public void AnotherControllersHandleIsNeverOpened()
    {
        var fixture = new NativeHidFixture();
        Assert.Null(NativeHid.Inspect(fixture.Api, "hid-instance", "path", BluetoothAddress.Parse("E1F2A3B41234")));
        Assert.Equal(0, fixture.Opens);
    }

    [Fact]
    public void FindingTheBluetoothAncestorStopsBeforeAnyFurtherParentAccess()
    {
        var fixture = new NativeHidFixture { Failure = "parent" };
        Assert.NotNull(NativeHid.Inspect(fixture.Api, "hid-instance", "path", Target));
        Assert.Equal(1, fixture.IdReads);
    }

    [Fact]
    public void CyclicAncestryIsBounded()
    {
        var fixture = new NativeHidFixture { Cycle = true };
        fixture.Nodes[0] = "not-a-bluetooth-parent";
        Assert.Null(NativeHid.Inspect(fixture.Api, "hid-instance", "path", Target));
        Assert.Equal(20, fixture.IdReads);
        Assert.Equal(0, fixture.Opens);
    }

    [Theory]
    [InlineData("locate", "Could not resolve a present HID devnode.")]
    [InlineData("id", "Could not inspect HID ancestry.")]
    [InlineData("parent", "Could not inspect HID parent.")]
    [InlineData("caps", "Could not inspect HID collection capabilities.")]
    public void NativeFailuresAreExplained(string failure, string message)
    {
        var fixture = new NativeHidFixture { Failure = failure };
        if (failure == "parent") fixture.Nodes[0] = "HID-child";
        var error = Assert.Throws<InvalidOperationException>(() => NativeHid.Inspect(fixture.Api, "hid-instance", "path", Target));
        Assert.Equal(message, error.Message);
        if (fixture.Handle is not null) Assert.True(fixture.Handle.IsClosed);
        Assert.Equal(failure == "caps" ? 1 : 0, fixture.Frees);
    }

    [Theory]
    [InlineData("open")]
    [InlineData("attributes")]
    [InlineData("preparsed")]
    public void Win32FailuresPreserveTheErrorCodeAndCloseHandles(string failure)
    {
        var fixture = new NativeHidFixture { Failure = failure };
        var error = Assert.Throws<Win32Exception>(() => NativeHid.Inspect(fixture.Api, "hid-instance", "path", Target));
        Assert.Equal(32, error.NativeErrorCode);
        Assert.True(fixture.Handle!.IsClosed);
        Assert.Equal(0, fixture.Frees);
    }

    [Theory]
    [InlineData((ushort)0, (ushort)0x2009)]
    [InlineData((ushort)0x057E, (ushort)0)]
    public void VendorAndProductMustBothMatch(ushort vendor, ushort product)
    {
        var fixture = new NativeHidFixture { Vendor = vendor, Product = product };
        Assert.Null(NativeHid.Inspect(fixture.Api, "hid-instance", "path", Target));
        Assert.True(fixture.Handle!.IsClosed);
        Assert.Equal(0, fixture.Frees);
    }

    [Theory]
    [InlineData((ushort)0, (ushort)5)]
    [InlineData((ushort)1, (ushort)3)]
    [InlineData((ushort)1, (ushort)6)]
    public void OtherHidCollectionsDoNotEstablishGamepadAvailability(ushort page, ushort usage)
    {
        var fixture = new NativeHidFixture { Page = page, Usage = usage };
        Assert.Null(NativeHid.Inspect(fixture.Api, "hid-instance", "path", Target));
        Assert.Equal(1, fixture.Frees);
        Assert.True(fixture.Handle!.IsClosed);
    }

    [Theory]
    [InlineData(0U, 0U)]
    [InlineData(0x408U, 0U)]
    [InlineData(8U, 1U)]
    public void NotStartedProblemFlagsAndProblemCodesAreUnhealthy(uint status, uint problem)
    {
        var fixture = new NativeHidFixture { Status = status, Problem = problem };
        Assert.Equal(new(true, false, (int)problem), NativeHid.Inspect(fixture.Api, "hid-instance", "path", Target)!.Observation);
    }

    [Fact]
    public void InaccessibleDevnodeStatusIsUnknown()
    {
        var fixture = new NativeHidFixture { Failure = "status" };
        Assert.Equal(new(true, null, null), NativeHid.Inspect(fixture.Api, "hid-instance", "path", Target)!.Observation);
    }

    [Fact]
    public void ProblemCodeConversionCannotSilentlyWrap()
    {
        var fixture = new NativeHidFixture { Problem = uint.MaxValue };
        Assert.Throws<OverflowException>(() => NativeHid.Inspect(fixture.Api, "hid-instance", "path", Target));
    }

    [Fact]
    public void NativeDefaultBindingsRejectANonexistentDevnodeWithoutHardware()
    {
        var error = Assert.Throws<InvalidOperationException>(() => NativeHid.Inspect("ProConReconnect-nonexistent-devnode", "unused", Target));
        Assert.Equal("Could not resolve a present HID devnode.", error.Message);
    }
}
