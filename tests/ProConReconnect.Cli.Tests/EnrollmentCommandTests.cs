using ProConReconnect.Core;

namespace ProConReconnect.Cli.Tests;

public sealed class EnrollmentCommandTests
{
    [Fact]
    public async Task ExplicitEnrollmentNeedsNoInteractiveInputAndSavesOnlyTheSelectedIdentity()
    {
        var fixture = new CliFixture { Redirected = true };
        fixture.Probe.Discover = (_, _, _) => throw new Exception("Unexpected discovery");
        Assert.Equal(0, await fixture.Run("enroll", "--device", CliFixture.Target.Value));
        VerifySavedIdentity(fixture, CliFixture.Target);
        VerifyEnrolledOutput(fixture);
        Assert.Equal("", fixture.Error.ToString());
    }

    [Theory]
    [InlineData("radio-off")]
    [InlineData("radio-unknown")]
    [InlineData("unpaired")]
    [InlineData("pairing-unknown")]
    [InlineData("hid-absent")]
    [InlineData("hid-unknown")]
    public async Task EveryRequiredPieceOfIdentityEvidenceMustBePositive(string missing)
    {
        var fixture = new CliFixture();
        fixture.Probe.Inspect = (_, _) => Task.FromResult(MissingEvidence(missing));
        Assert.Equal(20, await fixture.Run("enroll", "--device", CliFixture.Target.Value));
        Assert.Equal(0, fixture.Enrollment.Saves);
        VerifyRejectedOutput(fixture);
    }

    [Fact]
    public async Task InteractiveSelectionListsOnlyCorroboratedControllersAndUsesTheirDisplayedNumber()
    {
        var fixture = Interactive("2\n");
        Assert.Equal(0, await fixture.Run("enroll"));
        VerifyInteractiveChoice(fixture);
    }

    [Fact]
    public async Task FirstDisplayedControllerIsAValidSelection()
    {
        var fixture = Interactive("1\n");
        Assert.Equal(0, await fixture.Run("enroll"));
        Assert.Equal(CliFixture.Target, fixture.Enrollment.Address);
    }

    [Theory]
    [InlineData("0\n")]
    [InlineData("3\n")]
    [InlineData("not-a-number\n")]
    public async Task InvalidSelectionCannotWriteEnrollment(string input)
    {
        var fixture = Interactive(input);
        Assert.Equal(60, await fixture.Run("enroll"));
        VerifyNoEnrollment(fixture);
        Assert.Equal("Invalid controller selection.", fixture.Results.Single().GetProperty("error").GetString());
    }

    [Theory]
    [InlineData("")]
    [InlineData("\n")]
    public async Task EmptyInputCancelsWithoutInspectionOrSaving(string input)
    {
        var fixture = Interactive(input);
        Assert.Equal(30, await fixture.Run("enroll"));
        Assert.Equal(0, fixture.Enrollment.Saves);
        Assert.Empty(fixture.Probe.Inspections);
    }

    [Fact]
    public async Task NoninteractiveSelectionRequiresAnExplicitAddress()
    {
        var fixture = new CliFixture { Redirected = true };
        Assert.Equal(60, await fixture.Run("enroll"));
        Assert.Equal("Non-interactive enrolment requires --device.", fixture.Results.Single().GetProperty("error").GetString());
    }

    [Fact]
    public async Task ANameWithoutCorroborationCannotBeSelected()
    {
        var fixture = new CliFixture();
        fixture.Probe.Discover = (_, _, _) => Task.FromResult(new DiscoverySnapshot([new(CliFixture.Target, "Pro Controller", true, false, false)], true, []));
        Assert.Equal(60, await fixture.Run("enroll"));
        Assert.Equal("No corroborated controller found. Pair and connect the controller successfully first.", fixture.Results.Single().GetProperty("error").GetString());
        Assert.Empty(fixture.Probe.Inspections);
    }

    [Fact]
    public async Task UnenrollRemovesOnlyApplicationConfiguration()
    {
        var fixture = new CliFixture();
        Assert.Equal(0, await fixture.Run("unenroll"));
        VerifyUnenrolled(fixture);
    }

    private static void VerifySavedIdentity(CliFixture fixture, BluetoothAddress address)
    {
        Assert.Equal(1, fixture.Enrollment.Saves);
        Assert.Equal(address, fixture.Enrollment.Address);
        Assert.Equal(address, Assert.Single(fixture.Probe.Inspections));
    }

    private static void VerifyEnrolledOutput(CliFixture fixture)
    {
        var result = Assert.Single(fixture.Results);
        Assert.Equal("enrolled", result.GetProperty("kind").GetString());
        Assert.Equal(CliFixture.Target.Masked, result.GetProperty("device").GetString());
        Assert.Equal("Only application configuration was changed.", result.GetProperty("note").GetString());
    }

    private static void VerifyRejectedOutput(CliFixture fixture)
    {
        var result = Assert.Single(fixture.Results);
        Assert.Equal("enrollmentRejected", result.GetProperty("kind").GetString());
        Assert.Equal("Pair and connect the original controller successfully first; Bluetooth HID identity must be corroborated.", result.GetProperty("note").GetString());
        Assert.True(result.TryGetProperty("snapshot", out _));
    }

    private static void VerifyInteractiveChoice(CliFixture fixture)
    {
        Assert.Equal("E1F2A3B45678", fixture.Enrollment.Address!.Value);
        Assert.Equal("1. Original Switch Pro Controller (**:**:**:**:12:34)" + Environment.NewLine +
            "2. Original Switch Pro Controller (**:**:**:**:56:78)" + Environment.NewLine +
            "Select a controller number (Enter cancels): ", fixture.Error.ToString());
        Assert.DoesNotContain("A1B2C3D41234", fixture.Output.ToString());
    }

    private static void VerifyNoEnrollment(CliFixture fixture)
    {
        Assert.Equal(0, fixture.Enrollment.Saves);
        Assert.Empty(fixture.Probe.Inspections);
    }

    private static void VerifyUnenrolled(CliFixture fixture)
    {
        Assert.Equal(1, fixture.Enrollment.Removes);
        Assert.Null(fixture.Enrollment.Address);
        Assert.Empty(fixture.Probe.Inspections);
        VerifyUnenrolledOutput(fixture);
    }

    private static void VerifyUnenrolledOutput(CliFixture fixture)
    {
        var result = Assert.Single(fixture.Results);
        Assert.Equal("unenrolled", result.GetProperty("kind").GetString());
        Assert.Equal("Windows pairings were not changed.", result.GetProperty("note").GetString());
    }

    private static CliFixture Interactive(string input)
    {
        var fixture = new CliFixture { Input = input };
        fixture.Probe.Discover = (includeUnpaired, duration, _) =>
        {
            Assert.False(includeUnpaired);
            Assert.Equal(TimeSpan.FromSeconds(10), duration);
            return Task.FromResult(new DiscoverySnapshot([
                new(BluetoothAddress.Parse("112233445566"), "Pro Controller", true, false, false),
                new(CliFixture.Target, "Pro", true, false, true),
                new(BluetoothAddress.Parse("E1F2A3B45678"), "Other", true, false, true)], true, []));
        };
        return fixture;
    }

    private static DeviceSnapshot MissingEvidence(string name) => name switch
    {
        "radio-off" => CliFixture.Healthy with { RadioAvailable = false },
        "radio-unknown" => CliFixture.Healthy with { RadioAvailable = null },
        "unpaired" => CliFixture.Healthy with { Paired = false },
        "pairing-unknown" => CliFixture.Healthy with { Paired = null },
        "hid-absent" => CliFixture.Healthy with { HidPresent = false },
        _ => CliFixture.Healthy with { HidPresent = null }
    };
}
