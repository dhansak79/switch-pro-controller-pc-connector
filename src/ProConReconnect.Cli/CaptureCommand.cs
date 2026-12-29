using System.Diagnostics;
using ProConReconnect.Windows;

namespace ProConReconnect.Cli;

internal static class CaptureCommand
{
    public static async Task<int> RunAsync(CliOptions options, CliServices services, CancellationToken cancellationToken)
    {
        var address = options.Resolve(services.Enrollment);
        var probe = services.Probe;
        int seconds = options.Seconds(60);
        long started = services.Clock.GetTimestamp();
        CliOutput.Write(new
        {
            kind = "captureStarted", device = address.Masked,
            sessionId = Guid.NewGuid().ToString("N"),
            appVersion = typeof(Program).Assembly.GetName().Version!.ToString(),
            os = Environment.OSVersion.VersionString,
            durationSeconds = seconds, pollIntervalSeconds = 2,
            note = "Read-only polling; short transitions may be missed. No automatic failure classification or repair."
        }, services.Output);
        bool incomplete = false;
        do
        {
            var snapshot = await probe.InspectAsync(address, cancellationToken);
            incomplete |= CliOutput.Incomplete(snapshot);
            CliOutput.Write(new { kind = "snapshot", elapsedMilliseconds = (long)services.Clock.GetElapsedTime(started).TotalMilliseconds, snapshot }, services.Output);
            if (services.Clock.GetElapsedTime(started) >= TimeSpan.FromSeconds(seconds)) break;
            await Task.Delay(TimeSpan.FromSeconds(2), services.Clock, cancellationToken);
        } while (true);
        CliOutput.Write(new { kind = "captureEnded", elapsedMilliseconds = (long)services.Clock.GetElapsedTime(started).TotalMilliseconds, incomplete }, services.Output);
        return incomplete ? 20 : 0;
    }
}
