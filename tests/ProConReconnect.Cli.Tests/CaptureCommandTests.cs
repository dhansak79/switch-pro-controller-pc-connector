namespace ProConReconnect.Cli.Tests;

public sealed class CaptureCommandTests
{
    [Theory(Timeout = 2000)]
    [InlineData("monitor", false, false, 0)]
    [InlineData("diagnose", true, false, 20)]
    [InlineData("monitor", false, true, 20)]
    [InlineData("diagnose", true, true, 20)]
    public async Task CaptureKeepsAnyIncompleteObservationAndUsesMonotonicPolling(string command, bool firstPartial, bool secondPartial, int expectedExit)
    {
        var fixture = new CliFixture();
        int calls = 0;
        fixture.Probe.Inspect = (address, token) =>
        {
            Assert.Equal(CliFixture.Target, address);
            Assert.False(token.IsCancellationRequested);
            bool partial = calls++ == 0 ? firstPartial : secondPartial;
            return Task.FromResult(partial ? CliFixture.Healthy with { Connected = null } : CliFixture.Healthy);
        };
        var pending = fixture.Run(command, "--seconds", "1");
        Assert.False(pending.IsCompleted);
        Assert.Equal(1, calls);
        fixture.Clock.Advance(TimeSpan.FromSeconds(2));
        Assert.Equal(expectedExit, await pending);
        var results = fixture.Results;
        Assert.Equal(4, results.Length);
        AssertHeader(results[0]);
        Assert.Equal("snapshot", results[1].GetProperty("kind").GetString());
        Assert.Equal(0, results[1].GetProperty("elapsedMilliseconds").GetInt64());
        Assert.Equal(2000, results[2].GetProperty("elapsedMilliseconds").GetInt64());
        Assert.Equal("captureEnded", results[3].GetProperty("kind").GetString());
        Assert.Equal(2000, results[3].GetProperty("elapsedMilliseconds").GetInt64());
        Assert.Equal(expectedExit == 20, results[3].GetProperty("incomplete").GetBoolean());
        Assert.Equal(2, calls);
    }

    [Fact(Timeout = 2000)]
    public async Task ExactDurationBoundaryEndsBeforeAnotherDelay()
    {
        var fixture = new CliFixture();
        fixture.Probe.Inspect = (_, _) => { fixture.Clock.Advance(TimeSpan.FromSeconds(1)); return Task.FromResult(CliFixture.Healthy); };
        var pending = fixture.Run("diagnose", "--seconds", "1");
        Assert.True(pending.IsCompleted);
        Assert.Equal(0, await pending);
        Assert.Equal(3, fixture.Results.Length);
        Assert.Single(fixture.Probe.Inspections);
    }

    [Fact(Timeout = 2000)]
    public async Task CancellationDuringPollingIsReportedWithoutAnotherInspection()
    {
        var fixture = new CliFixture();
        using var cancellation = new CancellationTokenSource();
        var pending = ProConReconnect.Cli.Program.RunAsync(["monitor"], fixture.Services, cancellation.Token);
        Assert.False(pending.IsCompleted);
        cancellation.Cancel();
        Assert.Equal(30, await pending);
        Assert.Single(fixture.Probe.Inspections);
        Assert.Equal("cancelled", fixture.Results.Last().GetProperty("kind").GetString());
    }

    private static void AssertHeader(System.Text.Json.JsonElement header)
    {
        Assert.Equal("captureStarted", header.GetProperty("kind").GetString());
        Assert.Equal(CliFixture.Target.Masked, header.GetProperty("device").GetString());
        Assert.True(Guid.TryParseExact(header.GetProperty("sessionId").GetString(), "N", out _));
        Assert.Matches(@"\A\d+\.\d+\.\d+\.\d+\z", header.GetProperty("appVersion").GetString()!);
        Assert.Equal(Environment.OSVersion.VersionString, header.GetProperty("os").GetString());
        Assert.Equal(1, header.GetProperty("durationSeconds").GetInt32());
        Assert.Equal(2, header.GetProperty("pollIntervalSeconds").GetInt32());
        Assert.Equal("Read-only polling; short transitions may be missed. No automatic failure classification or repair.", header.GetProperty("note").GetString());
    }
}
