using ProConReconnect.Core;

namespace ProConReconnect.Core.Tests;

public sealed class BluetoothAddressTests
{
    [Theory]
    [InlineData("a1:b2:c3:d4:12:34")]
    [InlineData("a1-b2-c3-d4-12-34")]
    [InlineData("A1B2C3D41234")]
    public void ValidAddressesHaveOneStableIdentity(string text)
    {
        var address = BluetoothAddress.Parse(text);
        Assert.Equal("A1B2C3D41234", address.Value);
        Assert.Equal(BluetoothAddress.Parse("A1B2C3D41234"), address);
        Assert.Equal("**:**:**:**:12:34", address.Masked);
        Assert.Equal(address.Masked, address.ToString());
        Assert.NotEqual(BluetoothAddress.Parse("E1F2A3B41234"), address);
    }

    [Theory]
    [InlineData("")]
    [InlineData("ABCDEF")]
    [InlineData("A1:B2-C3:D4:12:34")]
    [InlineData("A1 B2 C3 D4 12 34")]
    [InlineData("A1B2C3D41234 OR 1")]
    [InlineData("A1B2C3D412345")]
    [InlineData(" A1B2C3D41234")]
    [InlineData("A1B2C3D41234\n")]
    public void AmbiguousAddressesAreRejected(string text)
    {
        var error = Assert.Throws<ArgumentException>(() => BluetoothAddress.Parse(text));
        Assert.Equal("Use twelve hexadecimal digits or six colon/hyphen-separated pairs.", error.Message);
    }

    [Theory]
    [InlineData("000000000000")]
    [InlineData("FFFFFFFFFFFF")]
    public void NonDeviceAddressesAreRejected(string text)
    {
        var error = Assert.Throws<ArgumentException>(() => BluetoothAddress.Parse(text));
        Assert.Equal("A zero or broadcast address cannot identify a controller.", error.Message);
    }

    [Fact]
    public void MissingAddressIdentifiesTheInvalidArgument()
    {
        var error = Assert.Throws<ArgumentNullException>(() => BluetoothAddress.Parse(null!));
        Assert.Equal("value", error.ParamName);
    }

    [Theory]
    [InlineData(@"BTHENUM\DEV_A1B2C3D41234\7&node", @"BTHENUM\DEV_[address]\7&node")]
    [InlineData("endpoint A1:B2:C3:D4:12:34 failed", "endpoint [address] failed")]
    [InlineData("controller a1-b2-c3-d4-12-34", "controller [address]")]
    [InlineData("no device identity here", "no device identity here")]
    [InlineData("", "")]
    public void DiagnosticRedactionPreservesOnlyNonIdentifyingText(string input, string expected) =>
        Assert.Equal(expected, Privacy.Redact(input));

    [Theory]
    [InlineData("A1B2C3D41234")]
    [InlineData("a1:b2:c3:d4:12:34")]
    [InlineData("a1-b2-c3-d4-12-34")]
    public void TryParseProducesTheSameStableIdentityWithoutExceptions(string input)
    {
        Assert.True(BluetoothAddress.TryParse(input, out var result));
        Assert.Equal(BluetoothAddress.Parse("A1B2C3D41234"), result);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("invalid")]
    [InlineData("000000000000")]
    [InlineData("FFFFFFFFFFFF")]
    public void TryParseClearsTheOutputWhenIdentityCannotBeEstablished(string? input)
    {
        Assert.False(BluetoothAddress.TryParse(input, out var result));
        Assert.Null(result);
    }
}
