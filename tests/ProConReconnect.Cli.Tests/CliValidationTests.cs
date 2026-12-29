using ProConReconnect.Cli;
using ProConReconnect.Core;

namespace ProConReconnect.Cli.Tests;

public sealed class CliValidationTests
{
    [Theory]
    [InlineData("status")]
    [InlineData("enroll")]
    public void AddressOptionsAreSupportedForBothSingleDeviceCommands(string command) =>
        Assert.Equal(CliFixture.Target, CliOptions.Parse([command, "--device", CliFixture.Target.Value]).Address);

    [Theory]
    [InlineData("status --device", "--device requires a value.")]
    [InlineData("status --device --seconds", "--device requires a value.")]
    [InlineData("discover --seconds", "--seconds requires a value.")]
    [InlineData("status --unknown", "Unknown or repeated option. Run procon --help.")]
    [InlineData("discover --seconds 1 --seconds 2", "Unknown or repeated option. Run procon --help.")]
    [InlineData("unexpected", "Unknown command. Run procon --help.")]
    [InlineData("diagnose --seconds 3601", "--seconds must be between 1 and 3600.")]
    public void InvalidRequestMessagesExplainTheRequiredCorrection(string text, string expected)
    {
        var error = Assert.Throws<ArgumentException>(() => CliOptions.Parse(text.Split(' ')));
        Assert.Equal(expected, error.Message);
    }

    [Fact]
    public void ExplicitInspectionAddressOverridesEnrollmentWithoutReadingIt()
    {
        var store = new MemoryEnrollment { Address = BluetoothAddress.Parse("E1F2A3B45678") };
        Assert.Equal(CliFixture.Target, CliOptions.Parse(["status", "--device", CliFixture.Target.Value]).Resolve(store));
        Assert.Equal(0, store.Reads);
    }

    [Fact]
    public void MissingEnrollmentNeedsAnExplicitReadOnlyAddress()
    {
        var store = new MemoryEnrollment { Address = null };
        var error = Assert.Throws<ArgumentException>(() => CliOptions.Parse(["status"]).Resolve(store));
        Assert.Equal("No controller enrolled. Run enroll, or supply --device for read-only inspection.", error.Message);
    }

    [Fact]
    public void EnrollmentIsUsedWhenNoAddressIsSupplied()
    {
        var store = new MemoryEnrollment();
        Assert.Equal(CliFixture.Target, CliOptions.Parse(["status"]).Resolve(store));
        Assert.Equal(1, store.Reads);
    }

    [Fact]
    public void IndependentUnknownSignalsKeepTheResultPartial()
    {
        Assert.False(CliOutput.Incomplete(CliFixture.Healthy));
        Assert.True(CliOutput.Incomplete(CliFixture.Healthy with { Connected = null }));
        Assert.True(CliOutput.Incomplete(CliFixture.Healthy with { HidPresent = false }));
        Assert.True(CliOutput.Incomplete(CliFixture.Healthy with { RadioAvailable = false, HidPresent = null }));
        Assert.False(CliOutput.Incomplete(CliFixture.Healthy with { RadioAvailable = false, HidPresent = false }));
    }
}
