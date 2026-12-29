using ProConReconnect.Cli;

namespace ProConReconnect.Cli.Tests;

public sealed class CliOptionsTests
{
    [Theory]
    [InlineData("discover")]
    [InlineData("enroll")]
    [InlineData("status")]
    [InlineData("unenroll")]
    [InlineData("monitor")]
    [InlineData("diagnose")]
    public void CommandsAcceptTheirDefaults(string command)
    {
        var options = CliOptions.Parse([command]);
        Assert.Equal(command, options.Command);
        Assert.Empty(options.Values);
        Assert.Null(options.Address);
        Assert.Equal(17, options.Seconds(17));
        Assert.False(options.Has("--include-unpaired"));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(60)]
    public void DiscoveryDurationIncludesItsBoundaries(int seconds)
    {
        var options = CliOptions.Parse(["discover", "--seconds", seconds.ToString(), "--include-unpaired", "--show-addresses"]);
        Assert.Equal(seconds, options.Seconds(10));
        Assert.True(options.Has("--include-unpaired"));
        Assert.True(options.Has("--show-addresses"));
    }

    [Theory]
    [InlineData("monitor")]
    [InlineData("diagnose")]
    public void CaptureCanRunForAnHourForTheExactAddress(string command)
    {
        var options = CliOptions.Parse([command, "--seconds", "3600", "--device", "a1:b2:c3:d4:12:34"]);
        Assert.Equal(3600, options.Seconds(60));
        Assert.Equal("A1B2C3D41234", options.Selected.Value);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("61")]
    [InlineData("tomorrow")]
    public void InvalidDiscoveryDurationIsExplained(string duration)
    {
        var error = Assert.Throws<ArgumentException>(() => CliOptions.Parse(["discover", "--seconds", duration]));
        Assert.Equal("--seconds must be between 1 and 60.", error.Message);
    }

    [Theory]
    [InlineData("repair --yes")]
    [InlineData("status --show-addresses")]
    [InlineData("status --device")]
    [InlineData("status --device --seconds")]
    [InlineData("status --device A1B2C3D41234 --device E1F2A3B41234")]
    [InlineData("diagnose --seconds 3601")]
    [InlineData("status --device 000000000000")]
    public void InvalidRequestsAreRejectedBeforePlatformAccess(string command) =>
        Assert.Throws<ArgumentException>(() => CliOptions.Parse(command.Split(' ')));
}
