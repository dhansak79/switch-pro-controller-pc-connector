using System.Text.Json;
using Microsoft.Extensions.Time.Testing;
using ProConReconnect.Cli;
using ProConReconnect.Core;

namespace ProConReconnect.Cli.Tests;

internal sealed class MemoryEnrollment : IEnrollmentStore
{
    internal BluetoothAddress? Address { get; set; } = CliFixture.Target;
    internal int Reads { get; private set; }
    internal int Saves { get; private set; }
    internal int Removes { get; private set; }
    public BluetoothAddress? Read() { Reads++; return Address; }
    public void Save(BluetoothAddress address) { Saves++; Address = address; }
    public void Remove() { Removes++; Address = null; }
}

internal sealed class FakeControllerProbe : IControllerProbe
{
    internal Func<BluetoothAddress, CancellationToken, Task<DeviceSnapshot>> Inspect { get; set; } =
        (_, _) => Task.FromResult(CliFixture.Healthy);
    internal Func<bool, TimeSpan, CancellationToken, Task<DiscoverySnapshot>> Discover { get; set; } =
        (_, _, _) => Task.FromResult(new DiscoverySnapshot([], true, []));
    internal List<BluetoothAddress> Inspections { get; } = [];
    public Task<DeviceSnapshot> InspectAsync(BluetoothAddress address, CancellationToken token)
    {
        Inspections.Add(address);
        return Inspect(address, token);
    }
    public Task<DiscoverySnapshot> DiscoverAsync(bool includeUnpaired, TimeSpan duration, CancellationToken token) => Discover(includeUnpaired, duration, token);
}

internal sealed class CliFixture
{
    internal static readonly BluetoothAddress Target = BluetoothAddress.Parse("A1B2C3D41234");
    internal static readonly DeviceSnapshot Healthy = new(DateTimeOffset.UnixEpoch, Target.Masked,
        true, true, true, true, true, true, [new(true, true, 0)], []);
    internal FakeControllerProbe Probe { get; } = new();
    internal MemoryEnrollment Enrollment { get; } = new();
    internal FakeTimeProvider Clock { get; } = new();
    internal StringWriter Output { get; } = new();
    internal StringWriter Error { get; } = new();
    internal string Input { get; set; } = "1\n";
    internal bool Redirected { get; set; }
    internal CliServices Services => new(Probe, Enrollment, new(new StringReader(Input), Output, Error, Redirected), Clock);
    internal JsonElement[] Results => Output.ToString().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries).Select(Parse).ToArray();
    internal Task<int> Run(params string[] args) => Program.RunAsync(args, Services, default);
    private static JsonElement Parse(string text)
    {
        using var document = JsonDocument.Parse(text);
        return document.RootElement.Clone();
    }
}
