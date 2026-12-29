namespace ProConReconnect.Cli;

internal static class Program
{
    public static async Task<int> Main(string[] args)
    {
        using var cancellation = new ConsoleCancellation();
        return await RunAsync(args, CliServices.ForConsole(), cancellation.Token);
    }

    internal static async Task<int> RunAsync(string[] args, CliServices services, CancellationToken token)
    {
        try
        {
            if (args.Length == 0 || args is ["--help"] or ["help"])
            {
                services.Output.WriteLine(Help);
                return 0;
            }
            return await ExecuteAsync(CliOptions.Parse(args), services, token);
        }
        catch (Exception ex) { return CliOutput.ReportError(ex, services.Output); }
    }

    internal static Task<int> ExecuteAsync(CliOptions options, CliServices services, CancellationToken cancellationToken) => options.Command switch
    {
        "discover" => ObservationCommands.DiscoverAsync(options, services, cancellationToken),
        "status" => ObservationCommands.StatusAsync(options, services, cancellationToken),
        "enroll" => EnrollmentCommands.EnrollAsync(options, services, cancellationToken),
        "unenroll" => Task.FromResult(EnrollmentCommands.Unenroll(services)),
        "monitor" or "diagnose" => CaptureCommand.RunAsync(options, services, cancellationToken),
        _ => throw new ArgumentException("Unknown command. Run procon --help.")
    };

    private const string Help = """
        ProConReconnect — M0 read-only diagnostic spike (Windows 11)

        procon discover [--include-unpaired] [--seconds 10] [--show-addresses]
        procon enroll [--device <bluetooth-address>]
        procon unenroll
        procon status [--device <bluetooth-address>]
        procon monitor [--device <bluetooth-address>] [--seconds 60]
        procon diagnose [--device <bluetooth-address>] [--seconds 60]

        Output is JSON/JSONL. Addresses are masked except when discover --show-addresses
        is explicitly used. Enrolment changes local app configuration only.
        Diagnostic capture polls every two seconds for at most one hour. Ctrl+C cancels.
        Pairing, unpairing, input reading and automatic failure detection are not implemented.
        Exit codes: 0 completed, 20 partial, 30 cancelled, 40 timed out, 50 failed,
        60 invalid request. Successful observation does not verify functional input.
        """;
}
