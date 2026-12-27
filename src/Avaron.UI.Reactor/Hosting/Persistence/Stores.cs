using System.Collections.Concurrent;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace Avaron.UI.Reactor.Hosting.Persistence;

public interface IWindowPersistenceStore
{
    bool TryRead(string id, [NotNullWhen(true)] out byte[]? data);
    void Write(string id, byte[] data);
}

public sealed class JsonFileStore : IWindowPersistenceStore
{
    public const long MaxFileSizeBytes = 1024 * 1024;
    private static readonly ConcurrentDictionary<string, object> Gates = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _gate;

    public JsonFileStore() : this(DefaultPath()) { }

    public JsonFileStore(string path)
    {
        Path = System.IO.Path.GetFullPath(path);
        _gate = Gates.GetOrAdd(Path, static _ => new object());
    }

    public string Path { get; }

    public static string DefaultPath() => System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        System.Reflection.Assembly.GetEntryAssembly()?.GetName().Name ?? "Avaron.UI.Reactor",
        "window-placement.json");

    public bool TryRead(string id, [NotNullWhen(true)] out byte[]? data)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        data = null;
        lock (_gate)
        {
            try
            {
                return ReadEntries().TryGetValue(id, out data);
            }
            catch (Exception exception) when (IsStorageFailure(exception))
            {
                Trace.TraceWarning("Could not read window placement: {0}", exception.Message);
                return false;
            }
        }
    }

    public void Write(string id, byte[] data)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentNullException.ThrowIfNull(data);
        lock (_gate)
        {
            var temporary = Path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                Dictionary<string, byte[]> entries;
                try { entries = ReadEntries(); }
                catch (JsonException) { entries = new(); }

                entries[id] = data;
                var bytes = JsonSerializer.SerializeToUtf8Bytes(entries);
                if (bytes.LongLength > MaxFileSizeBytes)
                    throw new IOException("The window placement file exceeds the size limit.");

                Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path)!);
                File.WriteAllBytes(temporary, bytes);
                File.Move(temporary, Path, overwrite: true);
            }
            catch (Exception exception) when (IsStorageFailure(exception))
            {
                Trace.TraceWarning("Could not save window placement: {0}", exception.Message);
            }
            finally
            {
                try { File.Delete(temporary); }
                catch (Exception exception) when (IsStorageFailure(exception))
                {
                    Trace.TraceWarning("Could not remove window placement temporary file: {0}", exception.Message);
                }
            }
        }
    }

    private Dictionary<string, byte[]> ReadEntries()
    {
        if (!File.Exists(Path)) return new();
        using var stream = File.OpenRead(Path);
        if (stream.Length > MaxFileSizeBytes)
            throw new JsonException("The window placement file exceeds the size limit.");
        return JsonSerializer.Deserialize<Dictionary<string, byte[]>>(stream) ?? new();
    }

    private static bool IsStorageFailure(Exception exception) =>
        exception is IOException or UnauthorizedAccessException or JsonException;
}

public sealed class PackagedSettingsStore : IWindowPersistenceStore
{
    private readonly JsonFileStore? _store;

    public PackagedSettingsStore()
    {
        if (PackageFamilyName() is { } family)
            _store = new JsonFileStore(System.IO.Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Packages", family, "LocalState", "window-placement.json"));
    }

    public static bool IsAvailable() => PackageFamilyName() is not null;

    public bool TryRead(string id, [NotNullWhen(true)] out byte[]? data)
    {
        data = null;
        return _store?.TryRead(id, out data) == true;
    }

    public void Write(string id, byte[] data) => _store?.Write(id, data);

    private static string? PackageFamilyName()
    {
        uint length = 0;
        const int insufficientBuffer = 122;
        if (GetCurrentPackageFamilyName(ref length, null) != insufficientBuffer) return null;
        var name = new System.Text.StringBuilder((int)length);
        return GetCurrentPackageFamilyName(ref length, name) == 0 ? name.ToString() : null;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetCurrentPackageFamilyName(ref uint length, System.Text.StringBuilder? name);
}

public sealed class UnpackagedAppDataStore : IWindowPersistenceStore
{
    private readonly JsonFileStore _store;

    public UnpackagedAppDataStore(string? path = null) => _store = new(path ?? JsonFileStore.DefaultPath());

    public UnpackagedAppDataStore(string publisher, string product)
    {
        ValidateSegment(publisher, nameof(publisher));
        ValidateSegment(product, nameof(product));
        _store = new(System.IO.Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            publisher, product, "window-placement.json"));
    }

    public bool TryRead(string id, [NotNullWhen(true)] out byte[]? data) => _store.TryRead(id, out data);
    public void Write(string id, byte[] data) => _store.Write(id, data);

    private static void ValidateSegment(string value, string parameter)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value, parameter);
        if (value is "." or ".." || value.IndexOfAny(System.IO.Path.GetInvalidFileNameChars()) >= 0)
            throw new ArgumentException("Expected a single directory name.", parameter);
    }
}
