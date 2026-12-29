using ProConReconnect.Core;
using ProConReconnect.Windows;

namespace ProConReconnect.Cli;

internal static class ObservationCommands
{
    public static async Task<int> DiscoverAsync(CliOptions options, CliServices services, CancellationToken cancellationToken)
    {
        var discovery = await services.Probe.DiscoverAsync(options.Has("--include-unpaired"),
            TimeSpan.FromSeconds(options.Seconds(10)), cancellationToken);
        CliOutput.Write(new
        {
            kind = "discovery", observedAt = DateTimeOffset.UtcNow,
            devices = discovery.Devices.Select(c => new
            {
                device = options.Has("--show-addresses") ? c.Address.Value : c.Address.Masked,
                name = Privacy.Redact(c.Name), c.Paired, c.CanPair, c.IdentityCorroborated
            }),
            discovery.EnumerationCompleted, discovery.Notes,
            note = "Names are display-only. Enrolment requires a present Bluetooth HID game controller with VID/PID 057E:2009."
        }, services.Output);
        return discovery.Notes.Count == 0 ? 0 : 20;
    }

    public static async Task<int> StatusAsync(CliOptions options, CliServices services, CancellationToken cancellationToken)
    {
        var snapshot = await services.Probe.InspectAsync(options.Resolve(services.Enrollment), cancellationToken);
        CliOutput.Write(new { kind = "snapshot", snapshot }, services.Output);
        return CliOutput.Incomplete(snapshot) ? 20 : 0;
    }
}
