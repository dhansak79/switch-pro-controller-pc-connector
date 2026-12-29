using System.Text.Json;
using System.Text.Json.Serialization;
using ProConReconnect.Core;

namespace ProConReconnect.Cli;

internal static class CliOutput
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() }
    };

    public static void Write(object value, TextWriter? output = null) =>
        (output ?? Console.Out).WriteLine(JsonSerializer.Serialize(value, JsonOptions));

    public static bool Incomplete(DeviceSnapshot snapshot) =>
        snapshot.State is ConnectionState.Unknown or ConnectionState.ConnectedHidMissing || snapshot.HidPresent is null;

    public static int ReportError(Exception exception, TextWriter? output = null)
    {
        var (code, result) = ErrorResult(exception);
        Write(result, output);
        return code;
    }

    private static (int Code, object Result) ErrorResult(Exception exception) => exception switch
    {
        OperationCanceledException => (30, new { kind = "cancelled", note = "Read-only operation cancelled; Windows pairings were not changed." }),
        TimeoutException => (40, new { kind = "timedOut", note = "A read-only Windows API exceeded its timeout; observations are incomplete." }),
        ArgumentException ex => (60, new { kind = "invalidRequest", error = Privacy.Redact(ex.Message) }),
        FileNotFoundException { FileName: not null } ex => (50, new { kind = "failed", error = "MissingDependency", dependency = Privacy.Redact(Path.GetFileName(ex.FileName)) }),
        _ => (50, new { kind = "failed", error = exception.GetType().Name, hresult = $"0x{exception.HResult:X8}" })
    };
}
