using ProConReconnect.Core;
using ProConReconnect.Windows;

namespace ProConReconnect.Windows.Tests;

public sealed class BluetoothIdentityTests
{
    [Fact]
    public void OnlyClassicBluetoothAncestorsCanIdentifyTheController()
    {
        var cases = new (string Id, string? Expected)[]
        {
            (@"BTHENUM\DEV_A1B2C3D41234\7&instance", "A1B2C3D41234"),
            (@"bthenum\dev_a1b2c3d41234\instance", "A1B2C3D41234"),
            (@"USB\VID_057E&PID_2009\A1B2C3D41234", null),
            (@"HID\VID_057E&PID_2009\A1B2C3D41234", null),
            (@"BTHLEDEVICE\DEV_A1B2C3D41234\instance", null),
            (@"ROOT\BTHENUM\DEV_A1B2C3D41234\instance", null),
            (@"BTHENUM\DEV_A1B2C3D412345\instance", null),
            (@"BTHENUM\DEV_A1B2C3D4123\instance", null),
            (@"BTHENUM\DEV_000000000000\instance", null),
            (@"BTHENUM\DEV_FFFFFFFFFFFF\instance", null)
        };
        foreach (var (id, expected) in cases)
        {
            var actual = NativeHid.AddressFromAncestor(id);
            var expectedAddress = expected is null ? null : BluetoothAddress.Parse(expected);
            if (actual != expectedAddress) throw new Exception("Bluetooth ancestry identity mismatch.");
        }
    }
}
