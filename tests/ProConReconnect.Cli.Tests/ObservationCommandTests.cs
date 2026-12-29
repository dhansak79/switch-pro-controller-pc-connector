using ProConReconnect.Core;

namespace ProConReconnect.Cli.Tests;

public sealed class ObservationCommandTests
{
    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 20)]
    public async Task DiscoveryShowsIndependentEvidenceAndReportsIncompleteEnumeration(bool partial, int expectedExit)
    {
        var fixture = new CliFixture();
        fixture.Probe.Discover = (includeUnpaired, duration, token) =>
        {
            Assert.False(includeUnpaired);
            Assert.Equal(TimeSpan.FromSeconds(10), duration);
            Assert.False(token.IsCancellationRequested);
            return Task.FromResult(new DiscoverySnapshot([new(CliFixture.Target, "Pro A1B2C3D41234", true, false, true)], !partial, partial ? ["Incomplete"] : []));
        };
        Assert.Equal(expectedExit, await fixture.Run("discover"));
        var result = Assert.Single(fixture.Results);
        Assert.Equal("discovery", result.GetProperty("kind").GetString());
        Assert.True(result.GetProperty("observedAt").TryGetDateTimeOffset(out _));
        Assert.Equal(!partial, result.GetProperty("enumerationCompleted").GetBoolean());
        Assert.Equal(partial ? 1 : 0, result.GetProperty("notes").GetArrayLength());
        var device = Assert.Single(result.GetProperty("devices").EnumerateArray());
        Assert.Equal(CliFixture.Target.Masked, device.GetProperty("device").GetString());
        Assert.Equal("Pro [address]", device.GetProperty("name").GetString());
        Assert.True(device.GetProperty("paired").GetBoolean());
        Assert.False(device.GetProperty("canPair").GetBoolean());
        Assert.True(device.GetProperty("identityCorroborated").GetBoolean());
        Assert.Equal("Names are display-only. Enrolment requires a present Bluetooth HID game controller with VID/PID 057E:2009.", result.GetProperty("note").GetString());
    }

    [Fact]
    public async Task ExplicitDiscoveryOptionsAreForwardedAndAddressDisclosureIsOptIn()
    {
        var fixture = new CliFixture();
        fixture.Probe.Discover = (includeUnpaired, duration, _) =>
        {
            Assert.True(includeUnpaired);
            Assert.Equal(TimeSpan.FromSeconds(3), duration);
            return Task.FromResult(new DiscoverySnapshot([new(CliFixture.Target, "Pro", false, true, false)], true, []));
        };
        Assert.Equal(0, await fixture.Run("discover", "--include-unpaired", "--show-addresses", "--seconds", "3"));
        var device = Assert.Single(fixture.Results.Single().GetProperty("devices").EnumerateArray());
        Assert.Equal(CliFixture.Target.Value, device.GetProperty("device").GetString());
        Assert.False(device.GetProperty("paired").GetBoolean());
        Assert.True(device.GetProperty("canPair").GetBoolean());
        Assert.False(device.GetProperty("identityCorroborated").GetBoolean());
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 20)]
    public async Task StatusUsesEnrollmentAndSerializesAnHonestSnapshot(bool partial, int expectedExit)
    {
        var fixture = new CliFixture();
        var snapshot = partial ? CliFixture.Healthy with { Connected = null } : CliFixture.Healthy;
        fixture.Probe.Inspect = (_, _) => Task.FromResult(snapshot);
        Assert.Equal(expectedExit, await fixture.Run("status"));
        Assert.Equal(CliFixture.Target, Assert.Single(fixture.Probe.Inspections));
        Assert.Equal(1, fixture.Enrollment.Reads);
        var result = Assert.Single(fixture.Results);
        Assert.Equal("snapshot", result.GetProperty("kind").GetString());
        Assert.Equal(partial ? "Unknown" : "HidAvailable", result.GetProperty("snapshot").GetProperty("state").GetString());
        Assert.False(result.GetProperty("snapshot").GetProperty("inputVerified").GetBoolean());
    }
}
