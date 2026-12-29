using System.Text.Json;
using ProConReconnect.Cli;

[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace ProConReconnect.Cli.Tests;

public sealed class CliOutputTests
{
    [Theory]
    [InlineData("cancelled", 30)]
    [InlineData("timedOut", 40)]
    [InlineData("invalidRequest", 60)]
    [InlineData("missingDependency", 50)]
    [InlineData("failed", 50)]
    public void ErrorsProduceDistinctStructuredResults(string kind, int expectedExitCode)
    {
        using var text = new StringWriter();
        var previous = Console.Out;
        int exitCode;
        try
        {
            Console.SetOut(text);
            exitCode = CliOutput.ReportError(Error(kind));
        }
        finally { Console.SetOut(previous); }
        Assert.Equal(expectedExitCode, exitCode);
        using var json = JsonDocument.Parse(text.ToString());
        Assert.Equal(kind == "missingDependency" ? "failed" : kind, json.RootElement.GetProperty("kind").GetString());
        Assert.DoesNotContain("A1B2C3D41234", text.ToString());
        AssertDetails(kind, json.RootElement);
    }

    private static Exception Error(string kind) => kind switch
    {
        "cancelled" => new OperationCanceledException(),
        "timedOut" => new TimeoutException(),
        "invalidRequest" => new ArgumentException("Bad A1B2C3D41234 address"),
        "missingDependency" => new FileNotFoundException("Missing dependency", "missing.dll"),
        _ => new IOException()
    };

    private static void AssertDetails(string kind, JsonElement result)
    {
        switch (kind)
        {
            case "cancelled": Assert.Equal("Read-only operation cancelled; Windows pairings were not changed.", result.GetProperty("note").GetString()); break;
            case "timedOut": Assert.Equal("A read-only Windows API exceeded its timeout; observations are incomplete.", result.GetProperty("note").GetString()); break;
            case "invalidRequest": Assert.Equal("Bad [address] address", result.GetProperty("error").GetString()); break;
            case "missingDependency":
                Assert.Equal("MissingDependency", result.GetProperty("error").GetString());
                Assert.Equal("missing.dll", result.GetProperty("dependency").GetString());
                break;
            default:
                Assert.Equal("IOException", result.GetProperty("error").GetString());
                Assert.Equal("0x80131620", result.GetProperty("hresult").GetString());
                break;
        }
    }
}
