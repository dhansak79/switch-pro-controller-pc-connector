using System.Text.Json;
using ProConReconnect.Core;

namespace ProConReconnect.Cli;

internal sealed class EnrollmentStore : IEnrollmentStore
{
    private readonly string directoryPath;
    internal string FilePath => Path.Combine(directoryPath, "controller.json");

    internal EnrollmentStore() : this(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ProConReconnect")) { }
    internal EnrollmentStore(string directoryPath) => this.directoryPath = directoryPath;

    public BluetoothAddress? Read()
    {
        if (!File.Exists(FilePath)) return null;
        var config = JsonSerializer.Deserialize<Enrollment>(File.ReadAllText(FilePath));
        if (config is null || config.Schema != 1)
            throw new InvalidOperationException("Enrolment configuration is invalid or has an unsupported schema.");
        return BluetoothAddress.Parse(config.Address);
    }

    public void Save(BluetoothAddress address)
    {
        if (Read() is { } previous && previous != address)
            throw new ArgumentException("A different controller is enrolled. Run unenroll before changing the selected controller.");
        Directory.CreateDirectory(directoryPath);
        var temporary = Path.Combine(directoryPath, Path.GetRandomFileName());
        try
        {
            File.WriteAllText(temporary, JsonSerializer.Serialize(new Enrollment(1, address.Value)));
            File.Move(temporary, FilePath, overwrite: true);
        }
        finally { File.Delete(temporary); }
    }

    public void Remove() => File.Delete(FilePath);
    private sealed record Enrollment(int Schema, string Address);
}
