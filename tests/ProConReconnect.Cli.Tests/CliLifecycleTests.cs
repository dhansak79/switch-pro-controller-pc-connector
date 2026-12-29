using System.Reflection;
using ProConReconnect.Cli;

namespace ProConReconnect.Cli.Tests;

public sealed class CliLifecycleTests
{
    [Theory]
    [InlineData("")]
    [InlineData("help")]
    [InlineData("--help")]
    public async Task HelpIsAvailableWithoutDeviceAccess(string argument)
    {
        var fixture = new CliFixture();
        fixture.Probe.Inspect = (_, _) => throw new Exception("Unexpected platform access");
        string[] args = argument.Length == 0 ? [] : [argument];
        Assert.Equal(0, await fixture.Run(args));
        Assert.Contains("ProConReconnect", fixture.Output.ToString());
        Assert.Contains("procon discover", fixture.Output.ToString());
        Assert.Contains("Exit codes:", fixture.Output.ToString());
    }

    [Fact]
    public async Task MainCreatesTheConsoleServicesAndDisposesCancellation()
    {
        var previous = Console.Out;
        using var output = new StringWriter();
        try
        {
            Console.SetOut(output);
            Assert.Equal(0, await Program.Main(["--help"]));
        }
        finally { Console.SetOut(previous); }
        Assert.Contains("ProConReconnect", output.ToString());
    }

    [Fact]
    public void ConsoleServicesUseTheActualStreamsAndSystemClock()
    {
        var services = CliServices.ForConsole();
        Assert.Same(Console.In, services.Input);
        Assert.Same(Console.Out, services.Output);
        Assert.Same(Console.Error, services.Error);
        Assert.Equal(Console.IsInputRedirected, services.InputRedirected);
        Assert.Same(TimeProvider.System, services.Clock);
        Assert.IsType<ProConReconnect.Windows.WindowsControllerProbe>(services.Probe);
        Assert.IsType<EnrollmentStore>(services.Enrollment);
    }

    [Fact]
    public void ConsoleCancellationCancelsTheSessionAndSuppressesImmediateTermination()
    {
        var cancellation = new ConsoleCancellation();
        var args = (ConsoleCancelEventArgs)Activator.CreateInstance(typeof(ConsoleCancelEventArgs),
            BindingFlags.Instance | BindingFlags.NonPublic, null, [ConsoleSpecialKey.ControlC], null)!;
        Assert.False(cancellation.Token.IsCancellationRequested);
        cancellation.OnCancel(null, args);
        Assert.True(args.Cancel);
        Assert.True(cancellation.Token.IsCancellationRequested);
        cancellation.Dispose();
        Assert.Throws<ObjectDisposedException>(() => cancellation.Token);
    }

    [Fact]
    public async Task DispatcherRejectsAnInvalidInternalCommand()
    {
        var fixture = new CliFixture();
        var error = await Assert.ThrowsAsync<ArgumentException>(() => Program.ExecuteAsync(new("unexpected", []), fixture.Services, default));
        Assert.Equal("Unknown command. Run procon --help.", error.Message);
    }

    [Fact]
    public void ConsoleSignalHandlerIsRegisteredAndUnregistered()
    {
        var cancellation = new ConsoleCancellation();
        try
        {
            Assert.Contains(RegisteredHandlers(), handler => ReferenceEquals(handler.Target, cancellation));
            cancellation.Dispose();
            Assert.DoesNotContain(RegisteredHandlers(), handler => ReferenceEquals(handler.Target, cancellation));
        }
        finally
        {
            Console.CancelKeyPress -= cancellation.OnCancel;
            Console.CancelKeyPress -= cancellation.OnCancel;
        }
    }

    private static IEnumerable<Delegate> RegisteredHandlers() => typeof(Console)
        .GetFields(BindingFlags.Static | BindingFlags.NonPublic)
        .Where(field => typeof(Delegate).IsAssignableFrom(field.FieldType))
        .Select(field => field.GetValue(null)).OfType<Delegate>()
        .SelectMany(handler => handler.GetInvocationList());

    [Fact]
    public async Task HelpWithExtraArgumentsIsAnInvalidCommand()
    {
        var fixture = new CliFixture();
        Assert.Equal(60, await fixture.Run("help", "extra"));
        Assert.Equal("Unknown command. Run procon --help.", fixture.Results.Single().GetProperty("error").GetString());
    }
}
