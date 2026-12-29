using ProConReconnect.Core;

namespace ProConReconnect.Cli;

internal sealed record CliOptions(string Command, Dictionary<string, string?> Values)
{
    private static readonly Dictionary<string, string[]> Allowed = new()
    {
        ["discover"] = ["--include-unpaired", "--show-addresses", "--seconds"],
        ["enroll"] = ["--device"], ["status"] = ["--device"], ["unenroll"] = [],
        ["monitor"] = ["--device", "--seconds"], ["diagnose"] = ["--device", "--seconds"]
    };

    public bool Has(string name) => Values.ContainsKey(name);
    public BluetoothAddress? Address => Values.TryGetValue("--device", out var raw) ? BluetoothAddress.Parse(raw!) : null;
    public BluetoothAddress Selected => Resolve(new EnrollmentStore());
    public BluetoothAddress Resolve(IEnrollmentStore store) => Address ?? store.Read()
        ?? throw new ArgumentException("No controller enrolled. Run enroll, or supply --device for read-only inspection.");

    public int Seconds(int fallback)
    {
        if (!Values.TryGetValue("--seconds", out var raw)) return fallback;
        int maximum = Command == "discover" ? 60 : 3600;
        return new InputRange(maximum, $"--seconds must be between 1 and {maximum}.").Parse(raw);
    }

    public static CliOptions Parse(string[] args)
    {
        if (!Allowed.TryGetValue(args[0], out var allowed))
            throw new ArgumentException("Unknown command. Run procon --help.");
        var values = new Dictionary<string, string?>();
        for (int i = 1; i < args.Length; i++)
        {
            string key = args[i];
            ValidateOption(key, allowed, values);
            values.Add(key, ReadValue(args, ref i));
        }
        var options = new CliOptions(args[0], values);
        _ = options.Seconds(10);
        _ = options.Address;
        return options;
    }

    private static void ValidateOption(string key, string[] allowed, Dictionary<string, string?> values)
    {
        if (!allowed.Contains(key, StringComparer.Ordinal) || values.ContainsKey(key))
            throw new ArgumentException("Unknown or repeated option. Run procon --help.");
    }

    private static string? ReadValue(string[] args, ref int index)
    {
        string key = args[index];
        if (key is not ("--device" or "--seconds")) return null;
        if (++index >= args.Length) throw new ArgumentException($"{key} requires a value.");
        if (args[index].StartsWith("--", StringComparison.Ordinal)) throw new ArgumentException($"{key} requires a value.");
        return args[index];
    }

}
