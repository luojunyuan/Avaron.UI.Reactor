using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using Avaron.UI.Reactor.Core;
using Microsoft.Win32;

namespace Compatibility;

internal static class CommandPickerChecks
{
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    public static async Task RunAsync(ReactorHost host)
    {
        await VerifyStandardCommandsAndRouting(host);
        await VerifyPickerMappingsAndCancellation();
    }

    private static async Task VerifyStandardCommandsAndRouting(ReactorHost host)
    {
        var invoked = 0;
        var command = StandardCommand.Delete(() => invoked++);
        Check(command.Label == "Delete" && command.Icon is SymbolIconData { Symbol: "Delete" } &&
            command.Accelerator is { Key: VirtualKey.Delete, Modifiers: VirtualKeyModifiers.None } && command.IsEnabled,
            "Standard Delete command metadata is incomplete.");

        host.Mount(_ => CommandHost([command], TextBox("command target")));
        var surface = (Border)host.Content;
        Visual sourceVisual = Window.GetWindow(surface) is { } window ? window : host;
        var presentation = PresentationSource.FromVisual(sourceVisual)
            ?? throw new InvalidOperationException("The WPF host has no presentation source for keyboard routing.");
        var key = new KeyEventArgs(Keyboard.PrimaryDevice, presentation, 0, Key.Delete)
        {
            RoutedEvent = Keyboard.PreviewKeyDownEvent,
            Source = surface,
        };
        surface.RaiseEvent(key);
        await host.WaitForIdleAsync();
        Check(invoked == 1 && key.Handled, "Enabled command did not route its WPF accelerator.");

        host.Mount(_ => CommandHost([StandardCommand.Delete(() => invoked++, canExecute: false)], TextBox("disabled")));
        var disabled = (Border)host.Content;
        disabled.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, presentation, 0, Key.Delete)
        {
            RoutedEvent = Keyboard.PreviewKeyDownEvent,
            Source = disabled,
        });
        Check(invoked == 1, "A disabled command was invoked through the key route.");

        var stale = disabled;
        host.Mount(_ => TextBlock("unbound"));
        stale.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, presentation, 0, Key.Delete)
        {
            RoutedEvent = Keyboard.PreviewKeyDownEvent,
            Source = stale,
        });
        Check(invoked == 1, "A released command host retained its keyboard subscription.");

        var asyncCommand = StandardCommand.Save(() => Task.CompletedTask, canExecute: false);
        Check(asyncCommand.ExecuteAsync is not null && !asyncCommand.IsEnabled &&
            asyncCommand.Accelerator is { Key: VirtualKey.S, Modifiers: VirtualKeyModifiers.Control },
            "Standard async command did not preserve disabled state or accelerator metadata.");
    }

    private static async Task VerifyPickerMappingsAndCancellation()
    {
        var open = PickerService.CreateOpenFileDialog(new FilePickerOptions([".txt", ".md"],
            PickerLocationId.DocumentsLibrary, "Open")
        {
            Title = "Open source",
            SuggestedFolder = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            InitialFileTypeIndex = 1,
        });
        Check(open.Filter == "Files|*.txt;*.md" && open.FilterIndex == 2 && open.Title == "Open source" &&
            open.InitialDirectory == Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            "OpenFileDialog options were not mapped to the WPF dialog.");

        var downloads = PickerService.CreateOpenFileDialog(new FilePickerOptions(
            SuggestedStartLocation: PickerLocationId.Downloads));
        Check(!string.Equals(downloads.InitialDirectory,
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                StringComparison.OrdinalIgnoreCase),
            "Downloads location was reduced to the user's profile instead of the known folder.");

        var choices = new[]
        {
            new FileTypeChoice("Text", [".txt", ".md"]),
            new FileTypeChoice("JSON", ["json"]),
        };
        var save = PickerService.CreateSaveFileDialog(new SaveFilePickerOptions(choices, "notes", CommitButtonText: "Save")
        {
            Title = "Save source",
            DefaultFileExtension = ".txt",
            InitialFileTypeIndex = 1,
            ShowOverwritePrompt = false,
        });
        Check(save.Filter == "Text|*.txt;*.md|JSON|*.json" && save.FilterIndex == 2 &&
            save.FileName == "notes" && save.DefaultExt == "txt" && save.AddExtension &&
            !save.OverwritePrompt && save.Title == "Save source",
            "SaveFileDialog options were not mapped to the WPF dialog.");

        var folder = PickerService.CreateFolderDialog(new FolderPickerOptions(PickerLocationId.Desktop, "Choose")
        {
            Title = "Choose folder",
            SuggestedStartFolder = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
        });
        Check(folder is OpenFolderDialog { Multiselect: false, Title: "Choose folder" } &&
            folder.InitialDirectory == Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
            "OpenFolderDialog options were not mapped to the WPF dialog.");

        var folderWithoutTitle = PickerService.CreateFolderDialog(new FolderPickerOptions(CommitButtonText: "Choose"));
        Check(folderWithoutTitle.Title == string.Empty,
            "Folder picker commit button text was incorrectly used as the window title.");

        var options = new FilePickerOptions([".txt"]);
        var cancelled = false;
        PickerService.FilePickerOverride = _ =>
        {
            cancelled = true;
            return Task.FromCanceled<PickFileResult?>(new CancellationToken(canceled: true));
        };
        try
        {
            Check(await PickerService.PickFileAsync(null, options) is null && cancelled,
                "Picker cancellation did not resolve as a null file result.");
        }
        finally
        {
            PickerService.FilePickerOverride = null;
        }

        PickerService.MultipleFolderPickerOverride = _ => Task.FromCanceled<IReadOnlyList<PickFolderResult>>(
            new CancellationToken(canceled: true));
        try
        {
            Check((await PickerService.PickMultipleFoldersAsync(null, new FolderPickerOptions())).Count == 0,
                "Multiple-folder cancellation did not resolve to an empty result.");
        }
        finally
        {
            PickerService.MultipleFolderPickerOverride = null;
        }
    }
}
