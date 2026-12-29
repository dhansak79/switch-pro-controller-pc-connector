using System.Text.Json;
using ProConReconnect.Cli;
using ProConReconnect.Core;

namespace ProConReconnect.Cli.Tests;

public sealed class EnrollmentStoreTests
{
    [Fact]
    public void DefaultLocationIsPerUserAndApplicationScoped()
    {
        Assert.Equal(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ProConReconnect", "controller.json"), new EnrollmentStore().FilePath);
    }

    [Fact]
    public void EnrollmentCanBeCreatedReadOverwrittenAndRemovedIdempotently()
    {
        using var directory = new StoreDirectory();
        var store = new EnrollmentStore(Path.Combine(directory.Path, "app"));
        Assert.Null(store.Read());
        store.Save(CliFixture.Target);
        Assert.Equal(CliFixture.Target, store.Read());
        store.Save(CliFixture.Target);
        Assert.Equal(CliFixture.Target, store.Read());
        using var json = JsonDocument.Parse(File.ReadAllText(store.FilePath));
        Assert.Equal(1, json.RootElement.GetProperty("Schema").GetInt32());
        Assert.Equal(CliFixture.Target.Value, json.RootElement.GetProperty("Address").GetString());
        Assert.Single(Directory.GetFiles(Path.GetDirectoryName(store.FilePath)!));
        store.Remove();
        store.Remove();
        Assert.Null(store.Read());
    }

    [Theory]
    [InlineData("null")]
    [InlineData("{\"Schema\":2,\"Address\":\"A1B2C3D41234\"}")]
    public void UnknownOrMissingConfigurationSchemaIsExplained(string text)
    {
        using var directory = new StoreDirectory();
        var store = new EnrollmentStore(directory.Path);
        File.WriteAllText(store.FilePath, text);
        var error = Assert.Throws<InvalidOperationException>(() => store.Read());
        Assert.Equal("Enrolment configuration is invalid or has an unsupported schema.", error.Message);
    }

    [Fact]
    public void CorruptJsonIsNotTreatedAsNoEnrollment()
    {
        using var directory = new StoreDirectory();
        var store = new EnrollmentStore(directory.Path);
        File.WriteAllText(store.FilePath, "not JSON");
        Assert.Throws<JsonException>(() => store.Read());
    }

    [Fact]
    public void SwitchingControllerRequiresUnenrollment()
    {
        using var directory = new StoreDirectory();
        var store = new EnrollmentStore(directory.Path);
        store.Save(CliFixture.Target);
        var error = Assert.Throws<ArgumentException>(() => store.Save(BluetoothAddress.Parse("E1F2A3B41234")));
        Assert.Equal("A different controller is enrolled. Run unenroll before changing the selected controller.", error.Message);
        Assert.Equal(CliFixture.Target, store.Read());
    }

    [Fact]
    public void FailedReplacementDeletesTheTemporaryFile()
    {
        using var directory = new StoreDirectory();
        var store = new EnrollmentStore(directory.Path);
        Directory.CreateDirectory(store.FilePath);
        Assert.Throws<UnauthorizedAccessException>(() => store.Save(CliFixture.Target));
        Assert.Empty(Directory.GetFiles(directory.Path));
    }

    private sealed class StoreDirectory : IDisposable
    {
        internal string Path { get; } = Directory.CreateTempSubdirectory("procon-store-test-").FullName;
        public void Dispose()
        {
            Assert.Equal(System.IO.Path.GetFullPath(System.IO.Path.GetTempPath()).TrimEnd(System.IO.Path.DirectorySeparatorChar), System.IO.Path.GetDirectoryName(Path));
            Directory.Delete(Path, recursive: true);
        }
    }
}
