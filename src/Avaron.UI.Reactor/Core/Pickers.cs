using System.Text;
using System.Runtime.InteropServices;
using System.IO;
using System.Windows;
using Microsoft.Win32;

namespace Avaron.UI.Reactor.Core
{

/// <summary>Known locations used as initial folders for WPF picker dialogs.</summary>
public enum PickerLocationId
{
    DocumentsLibrary,
    Desktop,
    Downloads,
    PicturesLibrary,
    MusicLibrary,
    VideosLibrary,
    ComputerFolder,
    HomeGroup,
    Objects3D,
    Unspecified,
}

/// <summary>Native view preference. WPF common dialogs may ignore this hint.</summary>
public enum PickerViewMode
{
    List,
    Thumbnail,
}

/// <summary>A labelled set of file extensions offered by a picker.</summary>
public sealed record FileTypeChoice(string Label, IReadOnlyList<string> Extensions);

/// <summary>Options for opening one or more files.</summary>
public sealed record FilePickerOptions(
    IReadOnlyList<string>? FileTypeFilter = null,
    PickerLocationId SuggestedStartLocation = PickerLocationId.DocumentsLibrary,
    string CommitButtonText = "")
{
    public PickerViewMode? ViewMode { get; init; }
    public string SettingsIdentifier { get; init; } = "";
    public string Title { get; init; } = "";
    public string SuggestedFolder { get; init; } = "";
    public string SuggestedStartFolder { get; init; } = "";
    public IReadOnlyList<FileTypeChoice>? FileTypeChoices { get; init; }
    public int? InitialFileTypeIndex { get; init; }
}

/// <summary>Options for selecting a folder.</summary>
public sealed record FolderPickerOptions(
    PickerLocationId SuggestedStartLocation = PickerLocationId.DocumentsLibrary,
    string CommitButtonText = "")
{
    public PickerViewMode? ViewMode { get; init; }
    public string SettingsIdentifier { get; init; } = "";
    public string Title { get; init; } = "";
    public string SuggestedFolder { get; init; } = "";
    public string SuggestedStartFolder { get; init; } = "";
}

/// <summary>Options for saving one file.</summary>
public sealed record SaveFilePickerOptions(
    IReadOnlyList<FileTypeChoice> FileTypeChoices,
    string SuggestedFileName = "",
    PickerLocationId SuggestedStartLocation = PickerLocationId.DocumentsLibrary,
    string CommitButtonText = "")
{
    public string SettingsIdentifier { get; init; } = "";
    public string Title { get; init; } = "";
    public string SuggestedFolder { get; init; } = "";
    public string SuggestedStartFolder { get; init; } = "";
    public string DefaultFileExtension { get; init; } = "";
    public int? InitialFileTypeIndex { get; init; }
    public bool ShowOverwritePrompt { get; init; } = true;
}

/// <summary>Result returned when a file dialog is accepted.</summary>
public sealed record PickFileResult(string Path);

/// <summary>Result returned when a folder dialog is accepted.</summary>
public sealed record PickFolderResult(string Path);

/// <summary>
/// WPF common-dialog adapter for Reactor's picker options. Override delegates
/// are available for tests and headless hosts; the default path creates native
/// dialogs only when a caller actually invokes a picker method.
/// </summary>
public static class PickerService
{
    public static Func<FilePickerOptions, Task<PickFileResult?>>? FilePickerOverride { get; set; }
    public static Func<FilePickerOptions, Task<IReadOnlyList<PickFileResult>>>? MultipleFilePickerOverride { get; set; }
    public static Func<FolderPickerOptions, Task<PickFolderResult?>>? FolderPickerOverride { get; set; }
    public static Func<FolderPickerOptions, Task<IReadOnlyList<PickFolderResult>>>? MultipleFolderPickerOverride { get; set; }
    public static Func<SaveFilePickerOptions, Task<PickFileResult?>>? SaveFilePickerOverride { get; set; }

    public static async Task<PickFileResult?> PickFileAsync(Window? owner, FilePickerOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        Validate(options);
        if (FilePickerOverride is { } overridePicker)
            return await CatchCancellation(overridePicker(options));

        try
        {
            var dialog = CreateOpenFileDialog(options);
            return dialog.ShowDialog(owner) == true ? new PickFileResult(dialog.FileName) : null;
        }
        catch (OperationCanceledException)
        {
            return null;
        }
    }

    public static async Task<IReadOnlyList<PickFileResult>> PickMultipleFilesAsync(Window? owner, FilePickerOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        Validate(options);
        if (MultipleFilePickerOverride is { } overridePicker)
            return await CatchCancellation(overridePicker(options), static () => (IReadOnlyList<PickFileResult>)Array.Empty<PickFileResult>());

        try
        {
            var dialog = CreateOpenFileDialog(options);
            dialog.Multiselect = true;
            return dialog.ShowDialog(owner) == true
                ? dialog.FileNames.Select(path => new PickFileResult(path)).ToArray()
                : Array.Empty<PickFileResult>();
        }
        catch (OperationCanceledException)
        {
            return Array.Empty<PickFileResult>();
        }
    }

    public static async Task<PickFolderResult?> PickFolderAsync(Window? owner, FolderPickerOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (FolderPickerOverride is { } overridePicker)
            return await CatchCancellation(overridePicker(options));

        try
        {
            var dialog = CreateFolderDialog(options);
            var result = dialog.ShowDialog();
            return result == true ? new PickFolderResult(dialog.FolderName) : null;
        }
        catch (OperationCanceledException)
        {
            return null;
        }
    }

    public static async Task<IReadOnlyList<PickFolderResult>> PickMultipleFoldersAsync(Window? owner, FolderPickerOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (MultipleFolderPickerOverride is { } overridePicker)
            return await CatchCancellation(overridePicker(options), static () => (IReadOnlyList<PickFolderResult>)Array.Empty<PickFolderResult>());
        try
        {
            var dialog = CreateFolderDialog(options);
            dialog.Multiselect = true;
            return dialog.ShowDialog(owner) == true
                ? dialog.FolderNames.Select(path => new PickFolderResult(path)).ToArray()
                : Array.Empty<PickFolderResult>();
        }
        catch (OperationCanceledException)
        {
            return Array.Empty<PickFolderResult>();
        }
    }

    public static async Task<PickFileResult?> PickSaveFileAsync(Window? owner, SaveFilePickerOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        Validate(options);
        if (SaveFilePickerOverride is { } overridePicker)
            return await CatchCancellation(overridePicker(options));

        try
        {
            var dialog = CreateSaveFileDialog(options);
            return dialog.ShowDialog(owner) == true ? new PickFileResult(dialog.FileName) : null;
        }
        catch (OperationCanceledException)
        {
            return null;
        }
    }

    public static OpenFileDialog CreateOpenFileDialog(FilePickerOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        Validate(options);
        var dialog = new OpenFileDialog
        {
            Filter = BuildFilter(options.FileTypeChoices, options.FileTypeFilter),
            FilterIndex = options.InitialFileTypeIndex is int index ? Math.Max(1, index + 1) : 1,
            InitialDirectory = ResolveInitialDirectory(options.SuggestedFolder, options.SuggestedStartFolder, options.SuggestedStartLocation),
            Title = options.Title ?? string.Empty,
            CheckFileExists = true,
            Multiselect = false,
        };
        return dialog;
    }

    public static SaveFileDialog CreateSaveFileDialog(SaveFilePickerOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        Validate(options);
        return new SaveFileDialog
        {
            Filter = BuildFilter(options.FileTypeChoices, null),
            FilterIndex = options.InitialFileTypeIndex is int index ? Math.Max(1, index + 1) : 1,
            InitialDirectory = ResolveInitialDirectory(options.SuggestedFolder, options.SuggestedStartFolder, options.SuggestedStartLocation),
            FileName = options.SuggestedFileName ?? string.Empty,
            DefaultExt = options.DefaultFileExtension ?? string.Empty,
            AddExtension = !string.IsNullOrWhiteSpace(options.DefaultFileExtension),
            OverwritePrompt = options.ShowOverwritePrompt,
            Title = options.Title ?? string.Empty,
        };
    }

    public static OpenFolderDialog CreateFolderDialog(FolderPickerOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        return new OpenFolderDialog
        {
            Title = options.Title ?? string.Empty,
            InitialDirectory = ResolveInitialDirectory(options.SuggestedFolder, options.SuggestedStartFolder, options.SuggestedStartLocation),
            Multiselect = false,
        };
    }

    public static string BuildFilter(IReadOnlyList<FileTypeChoice>? choices, IReadOnlyList<string>? extensions)
    {
        var groups = choices is { Count: > 0 }
            ? choices.Select(choice => (choice.Label, choice.Extensions))
            : extensions is { Count: > 0 }
                ? [("Files", extensions)]
                : [("All files", (IReadOnlyList<string>)[".*"])];

        var builder = new StringBuilder();
        foreach (var (label, values) in groups)
        {
            if (builder.Length > 0) builder.Append('|');
            builder.Append(label).Append('|');
            builder.Append(string.Join(';', values.Select(NormalizePattern)));
        }
        return builder.ToString();
    }

    private static string NormalizePattern(string extension)
    {
        extension = extension?.Trim() ?? string.Empty;
        if (extension.Length == 0) return "*.*";
        if (extension is ".*" or "*.*") return "*.*";
        return extension.StartsWith("*.", StringComparison.Ordinal) ? extension :
            extension[0] == '.' ? "*" + extension : "*." + extension;
    }

    private static string ResolveInitialDirectory(string suggested, string start, PickerLocationId location)
    {
        if (!string.IsNullOrWhiteSpace(suggested)) return suggested;
        if (!string.IsNullOrWhiteSpace(start)) return start;

        Guid? knownFolder = location switch
        {
            PickerLocationId.Desktop => KnownFolderIds.Desktop,
            PickerLocationId.DocumentsLibrary => KnownFolderIds.Documents,
            PickerLocationId.Downloads => KnownFolderIds.Downloads,
            PickerLocationId.MusicLibrary => KnownFolderIds.Music,
            PickerLocationId.Objects3D => KnownFolderIds.Objects3D,
            PickerLocationId.PicturesLibrary => KnownFolderIds.Pictures,
            PickerLocationId.VideosLibrary => KnownFolderIds.Videos,
            _ => null,
        };
        if (knownFolder is { } folder && TryGetKnownFolderPath(folder, out var path))
            return path;

        // Keep a useful fallback when the shell API is unavailable (for example in a
        // non-Windows test host). The Windows path above remains the source of truth,
        // including for redirected Downloads folders.
        return location switch
        {
            PickerLocationId.Desktop => Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
            PickerLocationId.Downloads => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"),
            PickerLocationId.PicturesLibrary => Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
            PickerLocationId.MusicLibrary => Environment.GetFolderPath(Environment.SpecialFolder.MyMusic),
            PickerLocationId.VideosLibrary => Environment.GetFolderPath(Environment.SpecialFolder.MyVideos),
            PickerLocationId.Objects3D => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "3D Objects"),
            PickerLocationId.ComputerFolder or PickerLocationId.HomeGroup or PickerLocationId.Unspecified => string.Empty,
            _ => Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
        };
    }

    private static bool TryGetKnownFolderPath(Guid folderId, out string path)
    {
        path = string.Empty;
        if (!OperatingSystem.IsWindows()) return false;

        var result = SHGetKnownFolderPath(ref folderId, 0, IntPtr.Zero, out var nativePath);
        if (result != 0 || nativePath == IntPtr.Zero) return false;
        try
        {
            path = Marshal.PtrToStringUni(nativePath) ?? string.Empty;
            return path.Length > 0;
        }
        finally
        {
            Marshal.FreeCoTaskMem(nativePath);
        }
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHGetKnownFolderPath(
        ref Guid rfid,
        uint flags,
        IntPtr token,
        out IntPtr path);

    private static class KnownFolderIds
    {
        public static readonly Guid Desktop = new("B4BFCC3A-DB2C-424C-B029-7FE99A87C641");
        public static readonly Guid Documents = new("FDD39AD0-238F-46AF-ADB4-6C85480369C7");
        public static readonly Guid Downloads = new("374DE290-123F-4565-9164-39C4925E467B");
        public static readonly Guid Music = new("4BD8D571-6D19-48D3-BE97-422220080E43");
        public static readonly Guid Objects3D = new("31C0DD25-9439-4F12-BF41-7FF4EDA38722");
        public static readonly Guid Pictures = new("33E28130-4E1E-4676-835A-98395C3BC3BB");
        public static readonly Guid Videos = new("18989B1D-99B5-455B-841C-AB7C74E4DDFC");
    }

    private static void Validate(FilePickerOptions options)
    {
        if (options.FileTypeChoices is not { } choices) return;
        ValidateChoices(choices);
    }

    private static void Validate(SaveFilePickerOptions options)
    {
        if (options.FileTypeChoices is not { Count: > 0 })
            throw new ArgumentException("At least one file type choice is required.", nameof(options));
        ValidateChoices(options.FileTypeChoices);
    }

    private static void ValidateChoices(IReadOnlyList<FileTypeChoice> choices)
    {
        var labels = new HashSet<string>(StringComparer.Ordinal);
        foreach (var choice in choices)
        {
            if (choice is null || string.IsNullOrWhiteSpace(choice.Label) || choice.Extensions is not { Count: > 0 })
                throw new ArgumentException("Each file type choice requires a label and at least one extension.", nameof(choices));
            if (!labels.Add(choice.Label))
                throw new ArgumentException($"File type choice '{choice.Label}' is listed more than once.", nameof(choices));
        }
    }

    private static async Task<T?> CatchCancellation<T>(Task<T?> operation) where T : class
    {
        try { return await operation; }
        catch (OperationCanceledException) { return null; }
    }

    private static async Task<T> CatchCancellation<T>(Task<T> operation, Func<T> fallback)
    {
        try { return await operation; }
        catch (OperationCanceledException) { return fallback(); }
    }

}
}

namespace Avaron.UI.Reactor
{
using Core;

public sealed partial class RenderContext
{
    public Task<PickFileResult?> PickFileAsync(FilePickerOptions options) =>
        PickerService.PickFileAsync(GetPickerOwner(), options);

    public Task<PickFolderResult?> PickFolderAsync(FolderPickerOptions options) =>
        PickerService.PickFolderAsync(GetPickerOwner(), options);

    public Task<IReadOnlyList<PickFileResult>> PickMultipleFilesAsync(FilePickerOptions options) =>
        PickerService.PickMultipleFilesAsync(GetPickerOwner(), options);

    public Task<IReadOnlyList<PickFolderResult>> PickMultipleFoldersAsync(FolderPickerOptions options) =>
        PickerService.PickMultipleFoldersAsync(GetPickerOwner(), options);

    public Task<PickFileResult?> PickSaveFileAsync(SaveFilePickerOptions options) =>
        PickerService.PickSaveFileAsync(GetPickerOwner(), options);

    private Window? GetPickerOwner() => Owner is { } host ? Window.GetWindow(host) : null;
}

public abstract partial class Component
{
    protected Task<PickFileResult?> PickFileAsync(FilePickerOptions options) => Hooks.PickFileAsync(options);
    protected Task<PickFolderResult?> PickFolderAsync(FolderPickerOptions options) => Hooks.PickFolderAsync(options);
    protected Task<IReadOnlyList<PickFileResult>> PickMultipleFilesAsync(FilePickerOptions options) => Hooks.PickMultipleFilesAsync(options);
    protected Task<IReadOnlyList<PickFolderResult>> PickMultipleFoldersAsync(FolderPickerOptions options) => Hooks.PickMultipleFoldersAsync(options);
    protected Task<PickFileResult?> PickSaveFileAsync(SaveFilePickerOptions options) => Hooks.PickSaveFileAsync(options);
}
}
