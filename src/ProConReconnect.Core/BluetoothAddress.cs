using System.Text.RegularExpressions;

namespace ProConReconnect.Core;

public sealed partial record BluetoothAddress
{
    public string Value { get; }
    public string Masked => $"**:**:**:**:{Value[8..10]}:{Value[10..12]}";
    private BluetoothAddress(string value) => Value = value;

    public static BluetoothAddress Parse(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        if (!AddressPattern().IsMatch(value))
            throw new ArgumentException("Use twelve hexadecimal digits or six colon/hyphen-separated pairs.");
        var normalized = Normalize(value);
        if (!IsDevice(normalized))
            throw new ArgumentException("A zero or broadcast address cannot identify a controller.");
        return new BluetoothAddress(normalized);
    }

    public static bool TryParse(string? value, out BluetoothAddress? address)
    {
        address = null;
        if (value is null) return false;
        if (!AddressPattern().IsMatch(value)) return false;
        var normalized = Normalize(value);
        if (!IsDevice(normalized)) return false;
        address = new(normalized);
        return true;
    }

    private static string Normalize(string value) => value.Replace(":", "").Replace("-", "").ToUpperInvariant();
    private static bool IsDevice(string value) => value is not ("000000000000" or "FFFFFFFFFFFF");

    public override string ToString() => Masked;

    [GeneratedRegex(@"\A(?:[0-9a-fA-F]{12}|[0-9a-fA-F]{2}(?::[0-9a-fA-F]{2}){5}|[0-9a-fA-F]{2}(?:-[0-9a-fA-F]{2}){5})\z")]
    private static partial Regex AddressPattern();
}

public static partial class Privacy
{
    // Also covers compact addresses embedded in Windows device IDs and exception text.
    public static string Redact(string value) => AddressLike().Replace(value, "[address]");

    [GeneratedRegex(@"(?i)(?:[0-9a-f]{2}[:-]){5}[0-9a-f]{2}|[0-9a-f]{12}")]
    private static partial Regex AddressLike();
}
