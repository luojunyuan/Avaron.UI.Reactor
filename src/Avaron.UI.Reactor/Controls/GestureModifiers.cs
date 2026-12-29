using System.Collections.Specialized;
using System.Diagnostics;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Avaron.UI.Reactor.Input
{

/// <summary>Phase reported by a continuous gesture.</summary>
public enum GesturePhase { Began, Changed, Ended, Cancelled }

public enum PanAxis { Both, Horizontal, Vertical }

public readonly record struct PanGesture(
    Point Translation, Point Delta, Point Velocity, Point Position,
    Point StartPosition, GesturePhase Phase, bool IsInertial);

public readonly record struct PinchGesture(
    double Scale, double ScaleDelta, Point Center, GesturePhase Phase, bool IsInertial);

public readonly record struct RotateGesture(
    double Angle, double AngleDelta, Point Center, GesturePhase Phase, bool IsInertial);

public readonly record struct LongPressGesture(Point Position, TimeSpan Duration, GesturePhase Phase);

[Flags]
public enum DragOperations
{
    None = 0,
    Copy = 1 << 0,
    Move = 1 << 1,
    Link = 1 << 2,
    All = Copy | Move | Link,
}

/// <summary>Keyboard and mouse modifiers active while a drag event is raised.</summary>
[Flags]
public enum DragDropModifiers
{
    None = 0,
    Ctrl = 1 << 0,
    Shift = 1 << 1,
    Alt = 1 << 2,
    LeftButton = 1 << 3,
    MiddleButton = 1 << 4,
    RightButton = 1 << 5,
    /// <summary>Alias for callers that use WPF's <see cref="ModifierKeys.Control"/> name.</summary>
    Control = Ctrl,
}

/// <summary>Outcome reported after a native WPF drag operation finishes.</summary>
public readonly record struct DragEndContext(
    DragOperations CompletedOperation,
    bool WasCancelled)
{
    /// <summary>Compatibility alias for the original WPF preview API.</summary>
    public DragOperations Operation => CompletedOperation;

    public DragEndContext(DragOperations operation)
        : this(operation, operation == DragOperations.None)
    {
    }
}

/// <summary>Mutable WPF equivalent of WinUI's drag indicator override.</summary>
public sealed class DragUIOverrideHandle
{
    public string? Caption { get; set; }
    public bool IsCaptionVisible { get; set; } = true;
    public bool IsContentVisible { get; set; } = true;
    public bool IsGlyphVisible { get; set; } = true;
}

/// <summary>
/// A drag payload backed by WPF <see cref="DataObject"/> formats.  Standard
/// text, URI, HTML, RTF, file paths and bitmap formats are copied into the data
/// object at drag start; typed and custom values remain available for same-process
/// drops through the in-memory object and transfer registry.
/// </summary>
public sealed class DragData
{
    internal const string ProcIdFormatId = "reactor/proc-id";
    internal const string TransferIdFormatId = "reactor/transfer-id";
    internal const string UriFormatId = "text/uri-list";
    private const string UriNativeFormatId = "UniformResourceLocator";

    internal sealed class FormatEntry
    {
        public object? EagerValue;
        public Func<object?>? SyncProvider;
        public Func<CancellationToken, Task<object?>>? AsyncProvider;

        public bool HasEager => SyncProvider is null && AsyncProvider is null && EagerValue is not null;

        public async Task<object?> ResolveAsync(CancellationToken cancellationToken)
        {
            if (EagerValue is not null) return EagerValue;
            if (AsyncProvider is not null) return await AsyncProvider(cancellationToken).ConfigureAwait(false);
            if (SyncProvider is not null) return SyncProvider();
            return null;
        }

        public object? ResolveSync()
        {
            if (EagerValue is not null) return EagerValue;
            if (SyncProvider is not null) return SyncProvider();
            return null;
        }
    }

    private readonly Dictionary<string, FormatEntry> _formatEntries = new(StringComparer.Ordinal);
    private readonly int _originProcessId = Process.GetCurrentProcess().Id;
    private static readonly Dictionary<Guid, DragData> Transfers = [];
    private static readonly object TransfersGate = new();

    public DragData()
    {
    }

    public static DragData Empty() => new();
    public static DragData Text(string text) => new DragData().WithText(text);
    public static DragData Typed<T>(T payload) => new DragData().WithTypedPayload(payload);

    public int OriginProcessId => _originProcessId;

    /// <summary>Returns the first synchronously available typed payload for legacy WPF callers.</summary>
    public object? Payload
    {
        get
        {
            foreach (var (formatId, entry) in _formatEntries)
            {
                if (formatId.StartsWith("reactor/typed/", StringComparison.Ordinal))
                    return entry.ResolveSync();
            }
            return null;
        }
    }

    public IReadOnlyCollection<string> AvailableFormats
    {
        get
        {
            var formats = new HashSet<string>(_formatEntries.Keys, StringComparer.Ordinal)
            {
                ProcIdFormatId,
            };
            if (_formatEntries.ContainsKey(DataFormats.UnicodeText))
                formats.Add(DataFormats.Text);
            return formats;
        }
    }

    public bool HasFormat(string formatId) =>
        formatId == ProcIdFormatId ||
        (formatId == DataFormats.Text && _formatEntries.ContainsKey(DataFormats.UnicodeText)) ||
        _formatEntries.ContainsKey(formatId);

    public static string TypedFormatId<T>() =>
        "reactor/typed/" + (typeof(T).FullName ?? typeof(T).Name);

    public DragData WithTypedPayload<T>(T payload)
    {
        SetEager(TypedFormatId<T>(), payload);
        return this;
    }

    public bool TryGetTypedPayload<T>(out T payload) =>
        TryGetCustomFormat(TypedFormatId<T>(), out payload);

    public DragData WithText(string text)
    {
        SetEager(DataFormats.UnicodeText, text);
        return this;
    }

    public DragData WithText(Func<string> provider)
    {
        ArgumentNullException.ThrowIfNull(provider);
        SetSyncProvider(DataFormats.UnicodeText, () => provider());
        return this;
    }

    public DragData WithText(Func<CancellationToken, Task<string>> provider)
    {
        ArgumentNullException.ThrowIfNull(provider);
        SetAsyncProvider(DataFormats.UnicodeText, async ct => await provider(ct).ConfigureAwait(false));
        return this;
    }

    public DragData WithUri(Uri uri)
    {
        ArgumentNullException.ThrowIfNull(uri);
        SetEager(UriFormatId, uri);
        return this;
    }

    public DragData WithUri(Func<Uri> provider)
    {
        ArgumentNullException.ThrowIfNull(provider);
        SetSyncProvider(UriFormatId, () => provider());
        return this;
    }

    public DragData WithUri(Func<CancellationToken, Task<Uri>> provider)
    {
        ArgumentNullException.ThrowIfNull(provider);
        SetAsyncProvider(UriFormatId, async ct => await provider(ct).ConfigureAwait(false));
        return this;
    }

    public DragData WithHtml(string html)
    {
        SetEager(DataFormats.Html, html);
        return this;
    }

    public DragData WithHtml(Func<string> provider)
    {
        ArgumentNullException.ThrowIfNull(provider);
        SetSyncProvider(DataFormats.Html, () => provider());
        return this;
    }

    public DragData WithHtml(Func<CancellationToken, Task<string>> provider)
    {
        ArgumentNullException.ThrowIfNull(provider);
        SetAsyncProvider(DataFormats.Html, async ct => await provider(ct).ConfigureAwait(false));
        return this;
    }

    public DragData WithRtf(string rtf)
    {
        SetEager(DataFormats.Rtf, rtf);
        return this;
    }

    public DragData WithRtf(Func<string> provider)
    {
        ArgumentNullException.ThrowIfNull(provider);
        SetSyncProvider(DataFormats.Rtf, () => provider());
        return this;
    }

    public DragData WithRtf(Func<CancellationToken, Task<string>> provider)
    {
        ArgumentNullException.ThrowIfNull(provider);
        SetAsyncProvider(DataFormats.Rtf, async ct => await provider(ct).ConfigureAwait(false));
        return this;
    }

    public DragData WithFiles(IEnumerable<IStorageItem> files)
    {
        ArgumentNullException.ThrowIfNull(files);
        SetEager(DataFormats.FileDrop, files.ToArray());
        return this;
    }

    public DragData WithFiles(Func<IEnumerable<IStorageItem>> provider)
    {
        ArgumentNullException.ThrowIfNull(provider);
        SetSyncProvider(DataFormats.FileDrop, () => provider().ToArray());
        return this;
    }

    public DragData WithFiles(Func<CancellationToken, Task<IEnumerable<IStorageItem>>> provider)
    {
        ArgumentNullException.ThrowIfNull(provider);
        SetAsyncProvider(DataFormats.FileDrop, async ct => (await provider(ct).ConfigureAwait(false)).ToArray());
        return this;
    }

    public DragData WithBitmap(RandomAccessStreamReference bitmap)
    {
        ArgumentNullException.ThrowIfNull(bitmap);
        SetEager(DataFormats.Bitmap, bitmap);
        return this;
    }

    public DragData WithBitmap(Func<RandomAccessStreamReference> provider)
    {
        ArgumentNullException.ThrowIfNull(provider);
        SetSyncProvider(DataFormats.Bitmap, () => provider());
        return this;
    }

    public DragData WithBitmap(Func<CancellationToken, Task<RandomAccessStreamReference>> provider)
    {
        ArgumentNullException.ThrowIfNull(provider);
        SetAsyncProvider(DataFormats.Bitmap, async ct => await provider(ct).ConfigureAwait(false));
        return this;
    }

    /// <summary>Stores local file paths. WPF's native file-drop format is path based.</summary>
    public DragData WithFiles(IEnumerable<string> files)
    {
        ArgumentNullException.ThrowIfNull(files);
        SetEager(DataFormats.FileDrop, files.ToArray());
        return this;
    }

    public DragData WithFiles(Func<IEnumerable<string>> provider)
    {
        ArgumentNullException.ThrowIfNull(provider);
        SetSyncProvider(DataFormats.FileDrop, () => provider().ToArray());
        return this;
    }

    public DragData WithFiles(Func<CancellationToken, Task<IEnumerable<string>>> provider)
    {
        ArgumentNullException.ThrowIfNull(provider);
        SetAsyncProvider(DataFormats.FileDrop, async ct => (await provider(ct).ConfigureAwait(false)).ToArray());
        return this;
    }

    public DragData WithBitmap(BitmapSource bitmap)
    {
        ArgumentNullException.ThrowIfNull(bitmap);
        SetEager(DataFormats.Bitmap, bitmap);
        return this;
    }

    public DragData WithBitmap(Func<BitmapSource> provider)
    {
        ArgumentNullException.ThrowIfNull(provider);
        SetSyncProvider(DataFormats.Bitmap, () => provider());
        return this;
    }

    public DragData WithBitmap(Func<CancellationToken, Task<BitmapSource>> provider)
    {
        ArgumentNullException.ThrowIfNull(provider);
        SetAsyncProvider(DataFormats.Bitmap, async ct => await provider(ct).ConfigureAwait(false));
        return this;
    }

    public DragData WithCustomFormat(string formatId, object payload)
    {
        ValidateFormatId(formatId);
        SetEager(formatId, payload);
        return this;
    }

    public DragData WithCustomFormat(string formatId, Func<object> provider)
    {
        ValidateFormatId(formatId);
        ArgumentNullException.ThrowIfNull(provider);
        SetSyncProvider(formatId, () => provider());
        return this;
    }

    public DragData WithCustomFormat(string formatId, Func<CancellationToken, Task<object>> provider)
    {
        ValidateFormatId(formatId);
        ArgumentNullException.ThrowIfNull(provider);
        SetAsyncProvider(formatId, async ct => await provider(ct).ConfigureAwait(false));
        return this;
    }

    public bool TryGetText(out string value) => TryGetAs(DataFormats.UnicodeText, out value!);
    public bool TryGetUri(out Uri value) => TryGetAs(UriFormatId, out value!);
    public bool TryGetHtml(out string value) => TryGetAs(DataFormats.Html, out value!);
    public bool TryGetRtf(out string value) => TryGetAs(DataFormats.Rtf, out value!);
    private static RandomAccessStreamReference? BitmapReference(object? value) => value switch
    {
        RandomAccessStreamReference reference => reference,
        BitmapSource source => RandomAccessStreamReference.CreateFromBitmap(source),
        _ => null,
    };

    private static BitmapSource? BitmapImageSource(object? value) => value switch
    {
        BitmapSource bitmap => bitmap,
        RandomAccessStreamReference reference => reference.ToBitmapSource(),
        _ => null,
    };

    private static IReadOnlyList<IStorageItem>? StorageItems(object? value) => value switch
    {
        IReadOnlyList<IStorageItem> items => items,
        IEnumerable<IStorageItem> items => items.ToArray(),
        IEnumerable<string> paths => paths.Select(path => new StorageItem(path)).ToArray(),
        _ => null,
    };

    public bool TryGetBitmap(out RandomAccessStreamReference value)
    {
        value = BitmapReference(_formatEntries.GetValueOrDefault(DataFormats.Bitmap)?.ResolveSync())!;
        return value is not null;
    }

    [OverloadResolutionPriority(-1)]
    public bool TryGetBitmap(out BitmapSource value)
    {
        value = BitmapImageSource(_formatEntries.GetValueOrDefault(DataFormats.Bitmap)?.ResolveSync())!;
        return value is not null;
    }

    public bool TryGetFiles(out IReadOnlyList<IStorageItem> value)
    {
        var files = StorageItems(_formatEntries.GetValueOrDefault(DataFormats.FileDrop)?.ResolveSync());
        value = files ?? [];
        return files is not null;
    }

    [OverloadResolutionPriority(-1)]
    public bool TryGetFiles(out IReadOnlyList<string> value)
    {
        var found = TryGetFiles(out IReadOnlyList<IStorageItem> files);
        value = files.Select(file => file.Path).ToArray();
        return found;
    }

    public bool TryGetSafeLocalFiles(out IReadOnlyList<IStorageItem> value)
    {
        TryGetFiles(out IReadOnlyList<IStorageItem> files);
        var safe = new List<IStorageItem>(files.Count);
        foreach (var file in files)
        {
            try
            {
                var path = file.Path;
                // Reject UNC, device and ambiguous paths before any network-capable filesystem operation.
                if (string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path) ||
                    path[0] is '\\' or '/' || (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                    continue;
                safe.Add(file);
            }
            catch
            {
                // A foreign storage item can fail even when reading Path.
            }
        }
        value = safe;
        return safe.Count > 0;
    }

    [OverloadResolutionPriority(-1)]
    public bool TryGetSafeLocalFiles(out IReadOnlyList<string> value)
    {
        var found = TryGetSafeLocalFiles(out IReadOnlyList<IStorageItem> files);
        value = files.Select(file => file.Path).ToArray();
        return found;
    }

    public bool TryGetCustomFormat<T>(string formatId, out T value)
    {
        if (_formatEntries.TryGetValue(formatId, out var entry) && entry.ResolveSync() is T cast)
        {
            value = cast;
            return true;
        }
        value = default!;
        return false;
    }

    public Task<string?> GetTextAsync(CancellationToken cancellationToken = default) =>
        GetAsAsync<string>(DataFormats.UnicodeText, cancellationToken);

    public Task<Uri?> GetUriAsync(CancellationToken cancellationToken = default) =>
        GetAsAsync<Uri>(UriFormatId, cancellationToken);

    public Task<string?> GetHtmlAsync(CancellationToken cancellationToken = default) =>
        GetAsAsync<string>(DataFormats.Html, cancellationToken);

    public Task<string?> GetRtfAsync(CancellationToken cancellationToken = default) =>
        GetAsAsync<string>(DataFormats.Rtf, cancellationToken);

    public async Task<IReadOnlyList<IStorageItem>> GetFilesAsync(CancellationToken cancellationToken = default) =>
        StorageItems(await GetAsAsync<object>(DataFormats.FileDrop, cancellationToken).ConfigureAwait(false)) ?? [];

    public async Task<IReadOnlyList<string>> GetFilePathsAsync(CancellationToken cancellationToken = default) =>
        (await GetFilesAsync(cancellationToken).ConfigureAwait(false)).Select(file => file.Path).ToArray();

    public async Task<RandomAccessStreamReference?> GetBitmapAsync(CancellationToken cancellationToken = default) =>
        BitmapReference(await GetAsAsync<object>(DataFormats.Bitmap, cancellationToken).ConfigureAwait(false));

    public async Task<BitmapSource?> GetBitmapSourceAsync(CancellationToken cancellationToken = default) =>
        BitmapImageSource(await GetAsAsync<object>(DataFormats.Bitmap, cancellationToken).ConfigureAwait(false));

    public async Task<T?> GetCustomFormatAsync<T>(string formatId, CancellationToken cancellationToken = default)
    {
        if (!_formatEntries.TryGetValue(formatId, out var entry))
            return default;
        var resolved = await entry.ResolveAsync(cancellationToken).ConfigureAwait(false);
        return resolved is T cast ? cast : default;
    }

    private void SetEager(string formatId, object? value) =>
        _formatEntries[formatId] = new FormatEntry { EagerValue = value };

    private void SetSyncProvider(string formatId, Func<object?> provider) =>
        _formatEntries[formatId] = new FormatEntry { SyncProvider = provider };

    private void SetAsyncProvider(string formatId, Func<CancellationToken, Task<object?>> provider) =>
        _formatEntries[formatId] = new FormatEntry { AsyncProvider = provider };

    private bool TryGetAs<T>(string formatId, out T value)
    {
        if (_formatEntries.TryGetValue(formatId, out var entry) && entry.ResolveSync() is T cast)
        {
            value = cast;
            return true;
        }
        value = default!;
        return false;
    }

    private async Task<T?> GetAsAsync<T>(string formatId, CancellationToken cancellationToken)
    {
        if (!_formatEntries.TryGetValue(formatId, out var entry))
            return default;
        var resolved = await entry.ResolveAsync(cancellationToken).ConfigureAwait(false);
        return resolved is T cast ? cast : default;
    }

    private static void ValidateFormatId(string formatId)
    {
        if (string.IsNullOrWhiteSpace(formatId))
            throw new ArgumentException("A drag format identifier is required.", nameof(formatId));
    }

    internal IReadOnlyDictionary<string, FormatEntry> FormatEntries => _formatEntries;

    internal static Guid Register(DragData data)
    {
        ArgumentNullException.ThrowIfNull(data);
        var id = Guid.NewGuid();
        lock (TransfersGate)
            Transfers[id] = data;
        return id;
    }

    internal static DragData? Resolve(Guid id)
    {
        lock (TransfersGate)
            return Transfers.TryGetValue(id, out var data) ? data : null;
    }

    internal static void Unregister(Guid id)
    {
        lock (TransfersGate)
            Transfers.Remove(id);
    }

    internal void PopulateDataObject(DataObject dataObject)
    {
        foreach (var (formatId, entry) in _formatEntries)
        {
            var value = entry.EagerValue ?? entry.ResolveSync();
            if (value is not null)
                WriteToDataObject(dataObject, formatId, value);
        }
    }

    private static void WriteToDataObject(DataObject dataObject, string formatId, object value)
    {
        if (formatId == DataFormats.UnicodeText && value is string text)
        {
            dataObject.SetText(text);
            return;
        }
        if (formatId == UriFormatId && value is Uri uri)
        {
            dataObject.SetData(UriFormatId, uri.AbsoluteUri);
            dataObject.SetData(UriNativeFormatId, uri.AbsoluteUri);
            return;
        }
        if (formatId == DataFormats.Html && value is string html)
        {
            dataObject.SetData(DataFormats.Html, html);
            return;
        }
        if (formatId == DataFormats.Rtf && value is string rtf)
        {
            dataObject.SetData(DataFormats.Rtf, rtf);
            return;
        }
        if (formatId == DataFormats.FileDrop && StorageItems(value) is { Count: > 0 } items)
        {
            var files = new StringCollection();
            files.AddRange(items.Select(item => item.Path).ToArray());
            dataObject.SetFileDropList(files);
            return;
        }
        if (formatId == DataFormats.Bitmap && BitmapImageSource(value) is { } bitmap)
        {
            dataObject.SetData(DataFormats.Bitmap, bitmap);
            return;
        }
        dataObject.SetData(formatId, value);
    }

    internal static DragData FromDataObject(IDataObject dataObject, int maxPayloadBytes = 4 * 1024 * 1024)
    {
        if (dataObject.GetData(TransferIdFormatId) is string idText && Guid.TryParse(idText, out var id) && Resolve(id) is { } registered)
            return registered;

        // Only a registered in-process transfer can supply a typed object. Bound
        // foreign representations independently, including the decoded bitmap.
        bool Fits(string content) => System.Text.Encoding.UTF8.GetByteCount(content) <= maxPayloadBytes;
        var result = new DragData();
        var textFormat = dataObject.GetDataPresent(DataFormats.UnicodeText)
            ? DataFormats.UnicodeText
            : DataFormats.Text;
        if (dataObject.GetDataPresent(textFormat) && dataObject.GetData(textFormat) is string text && Fits(text))
            result.WithText(text);
        var uriValue = dataObject.GetDataPresent(UriFormatId)
            ? dataObject.GetData(UriFormatId)
            : dataObject.GetData(UriNativeFormatId);
        if (uriValue is string uriText && Fits(uriText) && Uri.TryCreate(uriText, UriKind.Absolute, out var uri))
            result.WithUri(uri);
        if (dataObject.GetDataPresent(DataFormats.Html) && dataObject.GetData(DataFormats.Html) is string html && Fits(html))
            result.WithHtml(html);
        if (dataObject.GetDataPresent(DataFormats.Rtf) && dataObject.GetData(DataFormats.Rtf) is string rtf && Fits(rtf))
            result.WithRtf(rtf);
        if (dataObject.GetDataPresent(DataFormats.FileDrop))
        {
            var fileData = dataObject.GetData(DataFormats.FileDrop);
            if (fileData is string[] files)
                result.WithFiles(files);
            else if (fileData is StringCollection collection)
                result.WithFiles(collection.Cast<string>());
        }
        if (dataObject.GetDataPresent(DataFormats.Bitmap) && dataObject.GetData(DataFormats.Bitmap) is BitmapSource bitmap &&
            bitmap.PixelHeight > 0 && bitmap.Format.BitsPerPixel > 0 &&
            ((long)bitmap.PixelWidth * bitmap.Format.BitsPerPixel + 7) / 8 <= maxPayloadBytes / bitmap.PixelHeight)
            result.WithBitmap(bitmap);
        return result;
    }
}

/// <summary>Drop-target callback arguments for WPF drag events.</summary>
public sealed class DragTargetArgs
{
    public DragTargetArgs(
        DragData data,
        Point position,
        DragOperations allowedOperations,
        DragDropModifiers modifiers,
        DragUIOverrideHandle uiOverride)
    {
        Data = data ?? throw new ArgumentNullException(nameof(data));
        Position = position;
        AllowedOperations = allowedOperations;
        Modifiers = modifiers;
        UIOverride = uiOverride ?? throw new ArgumentNullException(nameof(uiOverride));
    }

    internal DragTargetArgs(DragData data, Point position, DragOperations allowedOperations, FrameworkElement target)
        : this(data, position, allowedOperations, DragDropModifiers.None, new DragUIOverrideHandle())
    {
        Target = target;
    }

    public DragData Data { get; }
    public Point Position { get; }
    public DragOperations AllowedOperations { get; }
    public DragDropModifiers Modifiers { get; }
    public DragOperations AcceptedOperation { get; set; }
    public DragUIOverrideHandle UIOverride { get; }
    public FrameworkElement? Target { get; internal set; }
}

public sealed record PanGestureConfig(Action<PanGesture> OnChanged)
{
    public Action<PanGesture>? OnBegan { get; init; }
    public Action<PanGesture>? OnEnded { get; init; }
    public Action<PanGesture>? OnCancelled { get; init; }
    public double MinimumDistance { get; init; }
    public PanAxis Axis { get; init; } = PanAxis.Both;
    public bool WithInertia { get; init; }
}

public sealed record PinchGestureConfig(Action<PinchGesture> OnChanged)
{
    public Action<PinchGesture>? OnBegan { get; init; }
    public Action<PinchGesture>? OnEnded { get; init; }
    public Action<PinchGesture>? OnCancelled { get; init; }
    public bool WithInertia { get; init; }
}

public sealed record RotateGestureConfig(Action<RotateGesture> OnChanged)
{
    public Action<RotateGesture>? OnBegan { get; init; }
    public Action<RotateGesture>? OnEnded { get; init; }
    public Action<RotateGesture>? OnCancelled { get; init; }
    public bool WithInertia { get; init; }
}

public sealed record LongPressGestureConfig(Action<LongPressGesture> OnTriggered)
{
    public TimeSpan MinimumDuration { get; init; } = TimeSpan.FromMilliseconds(500);
    public double CancelDistance { get; init; } = 10;
    public bool EnableMouseEmulation { get; init; }
}

public sealed record DragSourceConfig(Func<DragData> GetData)
{
    public DragOperations? AllowedOperations { get; init; }
    public Action<DragEndContext>? OnEnd { get; init; }
    public Func<bool>? CanDrag { get; init; }
}

public sealed record DropTargetConfig
{
    public Action<DragTargetArgs>? OnDrop { get; init; }
    public Action<DragTargetArgs>? OnDragEnter { get; init; }
    public Action<DragTargetArgs>? OnDragOver { get; init; }
    public Action<DragTargetArgs>? OnDragLeave { get; init; }
    public Action<DragTargetArgs>? TypedDrop { get; init; }
    public DragOperations AcceptedOperations { get; init; } = DragOperations.All;
    public int MaxPayloadBytes { get; init; } = 4 * 1024 * 1024;
}

/// <summary>Shared source/target operation negotiation helper.</summary>
public static class DragOperationNegotiation
{
    public static DragOperations Negotiate(DragOperations source, DragOperations target)
    {
        var intersection = source & target;
        if ((intersection & DragOperations.Move) != 0) return DragOperations.Move;
        if ((intersection & DragOperations.Copy) != 0) return DragOperations.Copy;
        if ((intersection & DragOperations.Link) != 0) return DragOperations.Link;
        return DragOperations.None;
    }
}

}

namespace Avaron.UI.Reactor.Core
{

/// <summary>Attached element data for opting a WPF subtree into window dragging.</summary>
public sealed record DragAttached(bool IsEnabled);

}

namespace Avaron.UI.Reactor
{

using Avaron.UI.Reactor.Input;

/// <summary>Drag source and target state carried by immutable element modifiers.</summary>
public sealed partial record ElementModifiers
{
    public PanGestureConfig? Pan { get; init; }
    public PinchGestureConfig? Pinch { get; init; }
    public RotateGestureConfig? Rotate { get; init; }
    public LongPressGestureConfig? LongPress { get; init; }
    public DragSourceConfig? DragSource { get; init; }
    public DropTargetConfig? DropTarget { get; init; }
}

/// <summary>
/// WPF gesture and drag/drop modifiers. The recognizers are kept in a weak table
/// so immutable element updates replace callbacks without adding duplicate native
/// event handlers.
/// </summary>
public static class GestureModifiers
{
    private static readonly ConditionalWeakTable<FrameworkElement, GestureState> States = new();

    public static T OnPan<T>(this T element,
        Action<PanGesture> onChanged,
        Action<PanGesture>? onEnded = null,
        Action<PanGesture>? onBegan = null,
        Action<PanGesture>? onCancelled = null,
        double minimumDistance = 0,
        PanAxis axis = PanAxis.Both,
        bool withInertia = false) where T : Element
    {
        ArgumentNullException.ThrowIfNull(onChanged);
        var config = new PanGestureConfig(onChanged)
        {
            OnEnded = onEnded, OnBegan = onBegan, OnCancelled = onCancelled,
            MinimumDistance = Math.Max(0, minimumDistance), Axis = axis, WithInertia = withInertia,
        };
        return element with { Modifiers = element.Modifiers with { Pan = config } };
    }

    public static T OnPinch<T>(this T element,
        Action<PinchGesture> onChanged,
        Action<PinchGesture>? onEnded = null,
        Action<PinchGesture>? onBegan = null,
        Action<PinchGesture>? onCancelled = null,
        bool withInertia = false) where T : Element
    {
        ArgumentNullException.ThrowIfNull(onChanged);
        var config = new PinchGestureConfig(onChanged)
        { OnEnded = onEnded, OnBegan = onBegan, OnCancelled = onCancelled, WithInertia = withInertia };
        return element with { Modifiers = element.Modifiers with { Pinch = config } };
    }

    public static T OnRotate<T>(this T element,
        Action<RotateGesture> onChanged,
        Action<RotateGesture>? onEnded = null,
        Action<RotateGesture>? onBegan = null,
        Action<RotateGesture>? onCancelled = null,
        bool withInertia = false) where T : Element
    {
        ArgumentNullException.ThrowIfNull(onChanged);
        var config = new RotateGestureConfig(onChanged)
        { OnEnded = onEnded, OnBegan = onBegan, OnCancelled = onCancelled, WithInertia = withInertia };
        return element with { Modifiers = element.Modifiers with { Rotate = config } };
    }

    public static T OnLongPress<T>(this T element,
        Action<LongPressGesture> onTriggered,
        TimeSpan? minimumDuration = null,
        double cancelDistance = 10,
        bool enableMouseEmulation = false) where T : Element
    {
        ArgumentNullException.ThrowIfNull(onTriggered);
        var config = new LongPressGestureConfig(onTriggered)
        {
            MinimumDuration = minimumDuration.GetValueOrDefault(TimeSpan.FromMilliseconds(500)),
            CancelDistance = Math.Max(0, cancelDistance), EnableMouseEmulation = enableMouseEmulation,
        };
        return element with { Modifiers = element.Modifiers with { LongPress = config } };
    }

    public static T OnLongPress<T>(this T element, Action onTriggered,
        TimeSpan? minimumDuration = null, double cancelDistance = 10,
        bool enableMouseEmulation = false) where T : Element
    {
        ArgumentNullException.ThrowIfNull(onTriggered);
        return element.OnLongPress(
            gesture => { if (gesture.Phase == GesturePhase.Began) onTriggered(); },
            minimumDuration, cancelDistance, enableMouseEmulation);
    }

    public static T OnDragStart<T, TPayload>(this T element,
        Func<TPayload> getPayload, DragOperations? allowedOperations = null,
        Action<DragEndContext>? onEnd = null) where T : Element
    {
        ArgumentNullException.ThrowIfNull(getPayload);
        var config = new DragSourceConfig(() => DragData.Typed(getPayload()))
        {
            AllowedOperations = allowedOperations,
            OnEnd = onEnd,
        };
        return element with { Modifiers = element.Modifiers with { DragSource = config } };
    }

    public static T OnDragStart<T>(this T element,
        Func<DragData> getData, DragOperations? allowedOperations = null,
        Action<DragEndContext>? onEnd = null) where T : Element
    {
        ArgumentNullException.ThrowIfNull(getData);
        var config = new DragSourceConfig(getData)
        {
            AllowedOperations = allowedOperations,
            OnEnd = onEnd,
        };
        return element with { Modifiers = element.Modifiers with { DragSource = config } };
    }

    public static T DraggableWhen<T>(this T element, Func<bool> canDrag) where T : Element
    {
        ArgumentNullException.ThrowIfNull(canDrag);
        return element with
        {
            Modifiers = element.Modifiers with
            {
                DragSource = (element.Modifiers.DragSource ?? new DragSourceConfig(DragData.Empty)) with { CanDrag = canDrag },
            },
        };
    }

    public static T OnDrop<T, TPayload>(this T element, Action<TPayload> onDrop,
        DragOperations acceptedOps = DragOperations.All) where T : Element
    {
        ArgumentNullException.ThrowIfNull(onDrop);
        var current = element.Modifiers.DropTarget ?? new DropTargetConfig();
        var config = current with
        {
            AcceptedOperations = acceptedOps,
            TypedDrop = args =>
            {
                if (args.Data.TryGetTypedPayload<TPayload>(out var payload))
                {
                    onDrop(payload);
                    if (args.AcceptedOperation == DragOperations.None)
                        args.AcceptedOperation = DragOperationNegotiation.Negotiate(args.AllowedOperations, acceptedOps);
                }
            },
        };
        return element with { Modifiers = element.Modifiers with { DropTarget = config } };
    }

    public static T OnDrop<T>(this T element, Action<DragTargetArgs> onDrop,
        DragOperations acceptedOps = DragOperations.All) where T : Element
    {
        ArgumentNullException.ThrowIfNull(onDrop);
        var config = (element.Modifiers.DropTarget ?? new DropTargetConfig()) with
        { OnDrop = onDrop, AcceptedOperations = acceptedOps };
        return element with
        { Modifiers = element.Modifiers with { DropTarget = config } };
    }

    public static T OnDragEnter<T>(this T element, Action<DragTargetArgs> handler) where T : Element
    {
        ArgumentNullException.ThrowIfNull(handler);
        var config = (element.Modifiers.DropTarget ?? new DropTargetConfig()) with { OnDragEnter = handler };
        return element with
        { Modifiers = element.Modifiers with { DropTarget = config } };
    }

    public static T OnDragOver<T>(this T element, Action<DragTargetArgs> handler) where T : Element
    {
        ArgumentNullException.ThrowIfNull(handler);
        var config = (element.Modifiers.DropTarget ?? new DropTargetConfig()) with { OnDragOver = handler };
        return element with
        { Modifiers = element.Modifiers with { DropTarget = config } };
    }

    public static T OnDragLeave<T>(this T element, Action<DragTargetArgs> handler) where T : Element
    {
        ArgumentNullException.ThrowIfNull(handler);
        var config = (element.Modifiers.DropTarget ?? new DropTargetConfig()) with { OnDragLeave = handler };
        return element with
        { Modifiers = element.Modifiers with { DropTarget = config } };
    }

    internal static void Apply(FrameworkElement control, ElementModifiers modifiers)
    {
        if (modifiers is { Pan: null, Pinch: null, Rotate: null, LongPress: null, DragSource: null, DropTarget: null })
        {
            Detach(control);
            return;
        }
        var state = States.GetValue(control, static _ => new GestureState());
        state.Pan = modifiers.Pan;
        state.Pinch = modifiers.Pinch;
        state.Rotate = modifiers.Rotate;
        state.LongPress = modifiers.LongPress;
        state.DragSource = modifiers.DragSource;
        state.DropTarget = modifiers.DropTarget;
        state.Attach(control);
    }

    /// <summary>Removes native drag handlers when a mounted element is disposed.</summary>
    internal static void Detach(FrameworkElement control)
    {
        if (States.TryGetValue(control, out var state))
            state.Detach(control);
    }

    private static DragOperations Negotiate(DragOperations allowed, DragOperations accepted)
        => DragOperationNegotiation.Negotiate(allowed, accepted);

    private sealed class GestureState
    {
        internal PanGestureConfig? Pan;
        internal PinchGestureConfig? Pinch;
        internal RotateGestureConfig? Rotate;
        internal LongPressGestureConfig? LongPress;
        internal DragSourceConfig? DragSource;
        internal DropTargetConfig? DropTarget;
        private bool _attached;
        private bool _panActive;
        private Point _panStart, _panLast;
        private DateTime _panLastTime;
        private readonly Dictionary<int, Point> _touches = [];
        private double _pinchStartDistance, _pinchLastScale, _rotateStartAngle, _rotateLastAngle;
        private bool _multiActive;
        private DateTime _longPressStart;
        private Point _longPressPosition;
        private DispatcherTimer? _longPressTimer;
        private bool _longPressTriggered;
        private bool _dragStarted;
        private Point _dragStart;

        private bool _originalAllowDrop;

        internal void Attach(FrameworkElement control)
        {
            if (_attached)
            {
                control.SetCurrentValue(UIElement.AllowDropProperty, _originalAllowDrop || DropTarget is not null);
                return;
            }
            _attached = true;
            _originalAllowDrop = control.AllowDrop;
            control.MouseLeftButtonDown += MouseDown;
            control.MouseMove += MouseMove;
            control.MouseLeftButtonUp += MouseUp;
            control.LostMouseCapture += LostCapture;
            control.TouchDown += TouchDown;
            control.TouchMove += TouchMove;
            control.TouchUp += TouchUp;
            control.SetCurrentValue(UIElement.AllowDropProperty, _originalAllowDrop || DropTarget is not null);
            control.DragEnter += DragEnter;
            control.DragOver += DragOver;
            control.DragLeave += DragLeave;
            control.Drop += Drop;
        }

        internal void Detach(FrameworkElement control)
        {
            if (!_attached) return;
            _attached = false;
            CancelLongPress();
            if (control.IsMouseCaptured) control.ReleaseMouseCapture();
            control.MouseLeftButtonDown -= MouseDown;
            control.MouseMove -= MouseMove;
            control.MouseLeftButtonUp -= MouseUp;
            control.LostMouseCapture -= LostCapture;
            control.TouchDown -= TouchDown;
            control.TouchMove -= TouchMove;
            control.TouchUp -= TouchUp;
            control.DragEnter -= DragEnter;
            control.DragOver -= DragOver;
            control.DragLeave -= DragLeave;
            control.Drop -= Drop;
            control.SetCurrentValue(UIElement.AllowDropProperty, _originalAllowDrop);
            States.Remove(control);
        }

        private void MouseDown(object? sender, MouseButtonEventArgs args)
        {
            if (sender is not FrameworkElement control) return;
            var point = args.GetPosition(control);
            _dragStart = point;
            _dragStarted = false;
            if (Pan is not null)
            {
                _panStart = _panLast = point;
                _panLastTime = DateTime.UtcNow;
                _panActive = false;
                control.CaptureMouse();
            }
            if (LongPress is { EnableMouseEmulation: true })
            {
                _longPressStart = DateTime.UtcNow;
                _longPressPosition = point;
                _longPressTriggered = false;
                _longPressTimer = new DispatcherTimer(DispatcherPriority.Input, control.Dispatcher)
                { Interval = LongPress.MinimumDuration };
                _longPressTimer.Tick += LongPressTick;
                _longPressTimer.Start();
            }
            args.Handled = Pan is not null || LongPress is not null || DragSource is not null;
        }

        private void MouseMove(object? sender, MouseEventArgs args)
        {
            if (sender is not FrameworkElement control || args.LeftButton != MouseButtonState.Pressed) return;
            var point = args.GetPosition(control);
            if (LongPress is not null && !_longPressTriggered && (point - _longPressPosition).Length > LongPress.CancelDistance)
                CancelLongPress();
            if (DragSource is { } source && !_dragStarted && (point - _dragStart).Length >= 4 &&
                (source.CanDrag?.Invoke() ?? true))
            {
                _dragStarted = true;
                var dragData = source.GetData() ?? DragData.Empty();
                var transferId = DragData.Register(dragData);
                try
                {
                    var data = new DataObject();
                    data.SetData(DragData.TransferIdFormatId, transferId.ToString("D"));
                    dragData.PopulateDataObject(data);
                    var effects = ToEffects(source.AllowedOperations ?? DragOperations.All);
                    var result = DragDrop.DoDragDrop(control, data, effects);
                    var operation = FromEffects(result);
                    source.OnEnd?.Invoke(new DragEndContext(operation, operation == DragOperations.None));
                }
                finally
                {
                    DragData.Unregister(transferId);
                    _dragStarted = false;
                }
                return;
            }
            if (Pan is null || !control.IsMouseCaptured) return;
            var total = point - _panStart;
            if (!_panActive)
            {
                var distance = Pan.Axis switch
                {
                    PanAxis.Horizontal => Math.Abs(total.X),
                    PanAxis.Vertical => Math.Abs(total.Y),
                    _ => total.Length,
                };
                if (distance < Pan.MinimumDistance) return;
                _panActive = true;
                var began = SnapshotPan(point, new Vector(), GesturePhase.Began);
                Pan.OnBegan?.Invoke(began);
            }
            var delta = point - _panLast;
            var elapsed = Math.Max(0.001, (DateTime.UtcNow - _panLastTime).TotalSeconds);
            var velocity = new Vector(delta.X / elapsed, delta.Y / elapsed);
            _panLast = point;
            _panLastTime = DateTime.UtcNow;
            Pan.OnChanged(SnapshotPan(point, delta, GesturePhase.Changed, velocity));
        }

        private void MouseUp(object? sender, MouseButtonEventArgs args)
        {
            if (sender is not FrameworkElement control) return;
            CancelLongPress(false);
            if (Pan is { } pan && _panActive)
            {
                var point = args.GetPosition(control);
                pan.OnEnded?.Invoke(SnapshotPan(point, new Vector(), GesturePhase.Ended));
            }
            _panActive = false;
            if (control.IsMouseCaptured) control.ReleaseMouseCapture();
        }

        private void LostCapture(object sender, MouseEventArgs args)
        {
            CancelLongPress();
            if (_panActive && Pan is { } pan)
                pan.OnCancelled?.Invoke(SnapshotPan(_panLast, new Vector(), GesturePhase.Cancelled));
            _panActive = false;
        }

        private PanGesture SnapshotPan(Point position, Vector delta, GesturePhase phase, Vector velocity = default)
        {
            var translation = position - _panStart;
            if (Pan?.Axis == PanAxis.Horizontal) { translation.Y = 0; delta.Y = 0; velocity.Y = 0; }
            else if (Pan?.Axis == PanAxis.Vertical) { translation.X = 0; delta.X = 0; velocity.X = 0; }
            return new PanGesture(
                new Point(translation.X, translation.Y),
                new Point(delta.X, delta.Y),
                new Point(velocity.X, velocity.Y),
                position, _panStart, phase, false);
        }

        private void LongPressTick(object? sender, EventArgs args)
        {
            if (LongPress is null) return;
            _longPressTriggered = true;
            _longPressTimer?.Stop();
            LongPress.OnTriggered(new LongPressGesture(_longPressPosition, DateTime.UtcNow - _longPressStart, GesturePhase.Began));
        }

        private void CancelLongPress(bool cancelled = true)
        {
            if (_longPressTimer is not null)
            {
                _longPressTimer.Stop();
                _longPressTimer.Tick -= LongPressTick;
                _longPressTimer = null;
            }
            if (_longPressTriggered && cancelled && LongPress is { } config)
                config.OnTriggered(new LongPressGesture(_longPressPosition, DateTime.UtcNow - _longPressStart, GesturePhase.Cancelled));
            else if (_longPressTriggered && !cancelled && LongPress is { } ended)
                ended.OnTriggered(new LongPressGesture(_longPressPosition, DateTime.UtcNow - _longPressStart, GesturePhase.Ended));
            _longPressTriggered = false;
        }

        private void TouchDown(object? sender, TouchEventArgs args)
        {
            if (sender is not FrameworkElement control) return;
            _touches[args.TouchDevice.Id] = args.GetTouchPoint(control).Position;
            if (_touches.Count == 2)
            {
                var pair = _touches.Values.Take(2).ToArray();
                _pinchStartDistance = _pinchLastScale = Distance(pair[0], pair[1]);
                _rotateStartAngle = _rotateLastAngle = Angle(pair[0], pair[1]);
                _multiActive = true;
                var center = Center(pair[0], pair[1]);
                Pinch?.OnBegan?.Invoke(new PinchGesture(1, 1, center, GesturePhase.Began, false));
                Rotate?.OnBegan?.Invoke(new RotateGesture(0, 0, center, GesturePhase.Began, false));
            }
        }

        private void TouchMove(object? sender, TouchEventArgs args)
        {
            if (sender is not FrameworkElement control || !_touches.ContainsKey(args.TouchDevice.Id)) return;
            _touches[args.TouchDevice.Id] = args.GetTouchPoint(control).Position;
            if (!_multiActive || _touches.Count < 2) return;
            var pair = _touches.Values.Take(2).ToArray();
            var distance = Distance(pair[0], pair[1]);
            var scale = _pinchStartDistance <= 0 ? 1 : distance / _pinchStartDistance;
            var center = Center(pair[0], pair[1]);
            Pinch?.OnChanged(new PinchGesture(scale, scale / Math.Max(.0001, _pinchLastScale), center, GesturePhase.Changed, false));
            _pinchLastScale = scale;
            var angle = Angle(pair[0], pair[1]);
            var delta = NormalizeAngle(angle - _rotateLastAngle);
            Rotate?.OnChanged(new RotateGesture(NormalizeAngle(angle - _rotateStartAngle), delta, center, GesturePhase.Changed, false));
            _rotateLastAngle = angle;
        }

        private void TouchUp(object? sender, TouchEventArgs args)
        {
            if (sender is not FrameworkElement control) return;
            _touches.Remove(args.TouchDevice.Id);
            if (_multiActive && _touches.Count < 2)
            {
                var center = _touches.Count == 1 ? _touches.Values.First() : new Point();
                Pinch?.OnEnded?.Invoke(new PinchGesture(_pinchLastScale, 1, center, GesturePhase.Ended, false));
                Rotate?.OnEnded?.Invoke(new RotateGesture(NormalizeAngle(_rotateLastAngle - _rotateStartAngle), 0, center, GesturePhase.Ended, false));
                _multiActive = false;
            }
        }

        private void DragEnter(object? sender, DragEventArgs args) => DispatchDrop(sender, args, static (state, value) => state.DropTarget?.OnDragEnter?.Invoke(value));
        private void DragOver(object? sender, DragEventArgs args) => DispatchDrop(sender, args, static (state, value) => state.DropTarget?.OnDragOver?.Invoke(value));
        private void DragLeave(object? sender, DragEventArgs args) => DispatchDrop(sender, args, static (state, value) => state.DropTarget?.OnDragLeave?.Invoke(value));
        private void Drop(object sender, DragEventArgs args)
        {
            if (sender is not FrameworkElement control || DropTarget is null) return;
            var value = MakeDropArgs(control, args);
            DropTarget.TypedDrop?.Invoke(value);
            DropTarget.OnDrop?.Invoke(value);
            args.Effects = ToEffects(value.AcceptedOperation == DragOperations.None
                ? Negotiate(value.AllowedOperations, DropTarget.AcceptedOperations)
                : value.AcceptedOperation);
            args.Handled = true;
        }

        private void DispatchDrop(object? sender, DragEventArgs args, Action<GestureState, DragTargetArgs> callback)
        {
            if (sender is not FrameworkElement control || DropTarget is null) return;
            var value = MakeDropArgs(control, args);
            callback(this, value);
            args.Effects = ToEffects(value.AcceptedOperation == DragOperations.None
                ? Negotiate(value.AllowedOperations, DropTarget.AcceptedOperations)
                : value.AcceptedOperation);
            args.Handled = true;
        }

        private DragTargetArgs MakeDropArgs(FrameworkElement control, DragEventArgs args)
        {
            var data = DragData.FromDataObject(args.Data, DropTarget!.MaxPayloadBytes);
            var result = new DragTargetArgs(
                data,
                args.GetPosition(control),
                FromEffects(args.AllowedEffects),
                GetModifiers(args),
                new DragUIOverrideHandle())
            {
                Target = control,
            };
            return result;
        }

        private static DragDropModifiers GetModifiers(DragEventArgs args)
        {
            var modifiers = DragDropModifiers.None;
            if ((args.KeyStates & DragDropKeyStates.ControlKey) != 0) modifiers |= DragDropModifiers.Ctrl;
            if ((args.KeyStates & DragDropKeyStates.ShiftKey) != 0) modifiers |= DragDropModifiers.Shift;
            if ((args.KeyStates & DragDropKeyStates.AltKey) != 0) modifiers |= DragDropModifiers.Alt;
            if ((args.KeyStates & DragDropKeyStates.LeftMouseButton) != 0) modifiers |= DragDropModifiers.LeftButton;
            if ((args.KeyStates & DragDropKeyStates.MiddleMouseButton) != 0) modifiers |= DragDropModifiers.MiddleButton;
            if ((args.KeyStates & DragDropKeyStates.RightMouseButton) != 0) modifiers |= DragDropModifiers.RightButton;
            return modifiers;
        }

        private static double Distance(Point a, Point b) => (a - b).Length;
        private static Point Center(Point a, Point b) => new((a.X + b.X) / 2, (a.Y + b.Y) / 2);
        private static double Angle(Point a, Point b) => Math.Atan2(b.Y - a.Y, b.X - a.X) * 180 / Math.PI;
        private static double NormalizeAngle(double angle) => angle > 180 ? angle - 360 : angle < -180 ? angle + 360 : angle;
        private static DragDropEffects ToEffects(DragOperations operations) =>
            ((operations & DragOperations.Move) != 0 ? DragDropEffects.Move : DragDropEffects.None) |
            ((operations & DragOperations.Copy) != 0 ? DragDropEffects.Copy : DragDropEffects.None) |
            ((operations & DragOperations.Link) != 0 ? DragDropEffects.Link : DragDropEffects.None);
        private static DragOperations FromEffects(DragDropEffects effects) =>
            ((effects & DragDropEffects.Move) != 0 ? DragOperations.Move : DragOperations.None) |
            ((effects & DragDropEffects.Copy) != 0 ? DragOperations.Copy : DragOperations.None) |
            ((effects & DragDropEffects.Link) != 0 ? DragOperations.Link : DragOperations.None);
    }
}

}
