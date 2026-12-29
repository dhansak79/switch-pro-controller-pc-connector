using ProConReconnect.Core;
using ProConReconnect.Windows;

namespace ProConReconnect.Cli;

internal interface IEnrollmentStore
{
    BluetoothAddress? Read();
    void Save(BluetoothAddress address);
    void Remove();
}

internal sealed record CliConsole(TextReader Input, TextWriter Output, TextWriter Error, bool InputRedirected);

internal sealed record CliServices(IControllerProbe Probe, IEnrollmentStore Enrollment, CliConsole Streams, TimeProvider Clock)
{
    internal TextReader Input => Streams.Input;
    internal TextWriter Output => Streams.Output;
    internal TextWriter Error => Streams.Error;
    internal bool InputRedirected => Streams.InputRedirected;
    internal static CliServices ForConsole() => new(new WindowsControllerProbe(), new EnrollmentStore(),
        new(Console.In, Console.Out, Console.Error, Console.IsInputRedirected), TimeProvider.System);
}
