using ProConReconnect.Core;
using ProConReconnect.Windows;

namespace ProConReconnect.Cli;

internal static class EnrollmentCommands
{
    public static async Task<int> EnrollAsync(CliOptions options, CliServices services, CancellationToken cancellationToken)
    {
        var probe = services.Probe;
        var address = options.Address ?? await SelectAsync(services, cancellationToken);
        var snapshot = await probe.InspectAsync(address, cancellationToken);
        if (!CanEnroll(snapshot))
        {
            CliOutput.Write(new { kind = "enrollmentRejected", snapshot, note = "Pair and connect the original controller successfully first; Bluetooth HID identity must be corroborated." }, services.Output);
            return 20;
        }
        services.Enrollment.Save(address);
        CliOutput.Write(new { kind = "enrolled", device = address.Masked, note = "Only application configuration was changed." }, services.Output);
        return 0;
    }

    public static int Unenroll(CliServices services)
    {
        services.Enrollment.Remove();
        CliOutput.Write(new { kind = "unenrolled", note = "Windows pairings were not changed." }, services.Output);
        return 0;
    }

    private static bool CanEnroll(DeviceSnapshot snapshot) =>
        snapshot.RadioAvailable == true && snapshot.Paired == true && snapshot.HidPresent == true;

    private static async Task<BluetoothAddress> SelectAsync(CliServices services, CancellationToken cancellationToken)
    {
        if (services.InputRedirected) throw new ArgumentException("Non-interactive enrolment requires --device.");
        var candidates = (await services.Probe.DiscoverAsync(false, TimeSpan.FromSeconds(10), cancellationToken)).Devices
            .Where(c => c.IdentityCorroborated).ToArray();
        if (candidates.Length == 0) throw new ArgumentException("No corroborated controller found. Pair and connect the controller successfully first.");
        for (int i = 0; i < candidates.Length; i++)
            services.Error.WriteLine($"{i + 1}. Original Switch Pro Controller ({candidates[i].Address.Masked})");
        services.Error.Write("Select a controller number (Enter cancels): ");
        var text = await services.Input.ReadLineAsync(cancellationToken);
        return Selection(text, candidates);
    }

    private static BluetoothAddress Selection(string? text, DeviceCandidate[] candidates)
    {
        if (string.IsNullOrEmpty(text)) throw new OperationCanceledException();
        return candidates[new InputRange(candidates.Length, "Invalid controller selection.").Parse(text) - 1].Address;
    }
}
