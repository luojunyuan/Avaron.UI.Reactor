using System.Runtime.InteropServices;
using System.Windows;
using NativeJumpList = System.Windows.Shell.JumpList;
using NativeJumpTask = System.Windows.Shell.JumpTask;

namespace Avaron.UI.Reactor.Hosting;
public sealed record JumpListItem(
    string Title,
    string Arguments,
    JumpListItemKind Kind = JumpListItemKind.Task,
    string? Description = null,
    WindowIcon? Icon = null,
    string? GroupCategory = null)
{
    /// <summary>
    /// Convenience factory for the recommended "Arguments == deep-link URI"
    /// convention. Equivalent to <c>new JumpListItem(title, uri, Task, ...)</c>;
    /// makes the navigation bridge discoverable so apps don't need to read the
    /// Arguments doc to know they can hand the activation to a
    /// <see cref="Microsoft.UI.Reactor.Navigation.DeepLinkMap{TRoute}"/>.
    /// (spec 036 §11.3 / §11.6)
    /// </summary>
    public static JumpListItem ForUri(
        string title,
        string uri,
        string? description = null,
        WindowIcon? icon = null,
        string? groupCategory = null)
    {
        ArgumentNullException.ThrowIfNull(title);
        ArgumentNullException.ThrowIfNull(uri);
        return new JumpListItem(
            Title: title,
            Arguments: uri,
            Kind: groupCategory is null ? JumpListItemKind.Task : JumpListItemKind.Custom,
            Description: description,
            Icon: icon,
            GroupCategory: groupCategory);
    }

    /// <summary>
    /// Build a jump-list entry whose <see cref="Arguments"/> string is
    /// tokenized: each element of <paramref name="arguments"/> becomes one
    /// argv slot when the launched process parses its command line via
    /// <c>CommandLineToArgvW</c>. Values containing whitespace, quotes, or
    /// backslashes are escaped so a malicious value can't break out into a
    /// neighbouring argument.
    /// <para>Use this factory whenever the arguments include data that did
    /// not originate from a string literal in your source code (deep-link
    /// payloads, file paths, user-typed identifiers). The raw-string
    /// <see cref="JumpListItem(string, string, JumpListItemKind, string?, WindowIcon?, string?)"/>
    /// constructor and <see cref="ForUri(string, string, string?, WindowIcon?, string?)"/>
    /// are still appropriate when the caller has already produced a
    /// well-formed deep-link URI. (spec 036 §11.3 security checklist)</para>
    /// </summary>
    public static JumpListItem ForCommandLine(
        string title,
        IEnumerable<string> arguments,
        string? description = null,
        WindowIcon? icon = null,
        string? groupCategory = null)
    {
        ArgumentNullException.ThrowIfNull(title);
        ArgumentNullException.ThrowIfNull(arguments);
        return new JumpListItem(
            Title: title,
            Arguments: EncodeArguments(arguments),
            Kind: groupCategory is null ? JumpListItemKind.Task : JumpListItemKind.Custom,
            Description: description,
            Icon: icon,
            GroupCategory: groupCategory);
    }

    /// <summary>
    /// Encode a sequence of argv-style argument values as a single command-line
    /// string compatible with <c>CommandLineToArgvW</c>. Whitespace, quotes,
    /// and trailing-backslash sequences are quoted/escaped per the documented
    /// MSVC parsing rules so that round-tripping the result through the OS
    /// command-line parser yields back the original sequence.
    /// </summary>
    /// <remarks>
    /// Useful directly for jump-list entries (see <see cref="ForCommandLine"/>),
    /// thumbnail-toolbar buttons, and any other surface where an argument
    /// string is handed to the shell for re-launch. Reactor's own CLI parser
    /// (<c>Reactor.Cli</c>) consumes <c>CommandLineToArgvW</c>-encoded input,
    /// so encoded strings round-trip without further escaping.
    /// </remarks>
    public static string EncodeArguments(IEnumerable<string> arguments)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        var sb = new global::System.Text.StringBuilder();
        bool first = true;
        foreach (var arg in arguments)
        {
            if (arg is null)
                throw new ArgumentException("Argument values must be non-null.", nameof(arguments));
            if (!first) sb.Append(' ');
            first = false;
            EncodeOneArgument(sb, arg);
        }
        return sb.ToString();
    }

    /// <summary>
    /// Encode a single argv value per <c>CommandLineToArgvW</c> rules.
    /// Public so callers building command lines piecewise can reuse the same
    /// escaper Reactor uses internally for jump-list entries.
    /// </summary>
    public static string EncodeArgument(string argument)
    {
        ArgumentNullException.ThrowIfNull(argument);
        var sb = new global::System.Text.StringBuilder(argument.Length + 2);
        EncodeOneArgument(sb, argument);
        return sb.ToString();
    }

    private static void EncodeOneArgument(global::System.Text.StringBuilder sb, string arg)
    {
        // CommandLineToArgvW parsing rules:
        //  - 2n backslashes followed by a `"` produce n backslashes + start/end quote
        //  - 2n+1 backslashes followed by a `"` produce n backslashes + literal quote
        //  - Backslashes not followed by `"` are literal
        // No special chars → emit as-is (saves a pair of quotes in the common case).
        if (arg.Length > 0 && arg.IndexOfAny(s_argvSpecialChars) < 0)
        {
            sb.Append(arg);
            return;
        }

        sb.Append('"');
        int pendingBackslashes = 0;
        foreach (var c in arg)
        {
            if (c == '\\')
            {
                pendingBackslashes++;
            }
            else if (c == '"')
            {
                // Each backslash before a `"` must be doubled, then the `"` itself escaped.
                sb.Append('\\', pendingBackslashes * 2 + 1);
                sb.Append('"');
                pendingBackslashes = 0;
            }
            else
            {
                if (pendingBackslashes > 0) { sb.Append('\\', pendingBackslashes); pendingBackslashes = 0; }
                sb.Append(c);
            }
        }
        // Trailing backslashes immediately before the closing quote must be doubled.
        if (pendingBackslashes > 0) sb.Append('\\', pendingBackslashes * 2);
        sb.Append('"');
    }

    private static readonly char[] s_argvSpecialChars = { ' ', '\t', '\n', '\v', '"' };
}

/// <summary>
/// Kind of jump-list entry. (spec 036 §11.3)
/// </summary>
public enum JumpListItemKind
{
    /// <summary>A regular task in the standard "Tasks" group.</summary>
    Task,
    /// <summary>A task in a custom <see cref="JumpListItem.GroupCategory"/>.</summary>
    Custom,
    /// <summary>A horizontal separator in the same group as the previous item.</summary>
    Separator,
}

public static class JumpList
{
    public static bool ShowFrequent { get; set; }
    public static bool ShowRecent { get; set; }
    public static string? AppUserModelId { get; set; }

    public static Task<IReadOnlyList<string>> UpdateAsync(IEnumerable<JumpListItem> items)
    {
        var application = GetApplication();
        ArgumentNullException.ThrowIfNull(items);
        var snapshot = items.ToArray();
        foreach (var item in snapshot)
        {
            if (item is null || item.Kind != JumpListItemKind.Separator && string.IsNullOrEmpty(item.Title))
                throw new ArgumentException("Non-separator jump-list entries require a title.", nameof(items));
        }
        var nativeItems = snapshot.Select(ToNativeItem).ToArray();
        SetAppId();

        var previous = NativeJumpList.GetJumpList(application);
        var list = previous ?? new NativeJumpList();
        list.ShowFrequentCategory = ShowFrequent;
        list.ShowRecentCategory = ShowRecent;
        list.JumpItems.Clear();
        list.JumpItems.AddRange(nativeItems);

        var removed = new HashSet<string>(StringComparer.Ordinal);
        void OnRemoved(object? sender, System.Windows.Shell.JumpItemsRemovedEventArgs args)
        {
            foreach (var task in args.RemovedItems.OfType<NativeJumpTask>())
                if (task.Arguments is not null) removed.Add(task.Arguments);
        }

        list.JumpItemsRemovedByUser += OnRemoved;
        try
        {
            if (previous is null) NativeJumpList.SetJumpList(application, list);
            else list.Apply();
        }
        finally { list.JumpItemsRemovedByUser -= OnRemoved; }
        return Task.FromResult<IReadOnlyList<string>>(removed.ToArray());
    }

    public static Task<IReadOnlyList<string>> ClearAsync() => UpdateAsync(Array.Empty<JumpListItem>());

    public static Task<IReadOnlyList<string>> GetRemovedArgumentsAsync()
    {
        GetApplication();
        SetAppId();
        return Task.FromResult(JumpListRemovedArguments.Read(AppUserModelId));
    }

    internal static NativeJumpTask ToNativeItem(JumpListItem item)
    {
        if (item.Kind == JumpListItemKind.Separator) return new();
        return new()
        {
            ApplicationPath = Environment.ProcessPath,
            Arguments = item.Arguments,
            Title = item.Title,
            Description = item.Description,
            CustomCategory = item.Kind == JumpListItemKind.Custom ? item.GroupCategory : null,
            IconResourcePath = item.Icon is { Kind: WindowIconKind.Path } icon
                ? System.IO.Path.GetFullPath(icon.Source) : null
        };
    }

    private static Application GetApplication()
    {
        var application = Application.Current
            ?? throw new InvalidOperationException("Jump-list operations require a running WPF application.");
        application.Dispatcher.VerifyAccess();
        return application;
    }

    private static void SetAppId()
    {
        if (Persistence.PackagedSettingsStore.IsAvailable()) return;
        if (string.IsNullOrWhiteSpace(AppUserModelId))
            throw new InvalidOperationException("Set JumpList.AppUserModelId before using an unpackaged jump list.");

        Marshal.ThrowExceptionForHR(SetCurrentProcessExplicitAppUserModelID(AppUserModelId));
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int SetCurrentProcessExplicitAppUserModelID(string appId);
}
