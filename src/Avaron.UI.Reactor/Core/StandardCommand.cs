using System.Windows.Input;
using Avaron.UI.Reactor.Localization;

namespace Avaron.UI.Reactor.Core;

/// <summary>
/// Creates the standard application commands with the same labels, icons and
/// keyboard accelerators on every WPF surface.
/// </summary>
public static class StandardCommand
{
    public static Command Cut(Action execute, bool canExecute = true) => Create(ReactorStringKeys.CommandCut, "Cut", "Cut", Key.X, ModifierKeys.Control, execute, null, canExecute);
    public static Command Cut(Func<Task> executeAsync, bool canExecute = true) => Create(ReactorStringKeys.CommandCut, "Cut", "Cut", Key.X, ModifierKeys.Control, null, executeAsync, canExecute);
    public static Command Copy(Action execute, bool canExecute = true) => Create(ReactorStringKeys.CommandCopy, "Copy", "Copy", Key.C, ModifierKeys.Control, execute, null, canExecute);
    public static Command Copy(Func<Task> executeAsync, bool canExecute = true) => Create(ReactorStringKeys.CommandCopy, "Copy", "Copy", Key.C, ModifierKeys.Control, null, executeAsync, canExecute);
    public static Command Paste(Action execute, bool canExecute = true) => Create(ReactorStringKeys.CommandPaste, "Paste", "Paste", Key.V, ModifierKeys.Control, execute, null, canExecute);
    public static Command Paste(Func<Task> executeAsync, bool canExecute = true) => Create(ReactorStringKeys.CommandPaste, "Paste", "Paste", Key.V, ModifierKeys.Control, null, executeAsync, canExecute);
    public static Command Undo(Action execute, bool canExecute = true) => Create(ReactorStringKeys.CommandUndo, "Undo", "Undo", Key.Z, ModifierKeys.Control, execute, null, canExecute);
    public static Command Undo(Func<Task> executeAsync, bool canExecute = true) => Create(ReactorStringKeys.CommandUndo, "Undo", "Undo", Key.Z, ModifierKeys.Control, null, executeAsync, canExecute);
    public static Command Redo(Action execute, bool canExecute = true) => Create(ReactorStringKeys.CommandRedo, "Redo", "Redo", Key.Y, ModifierKeys.Control, execute, null, canExecute);
    public static Command Redo(Func<Task> executeAsync, bool canExecute = true) => Create(ReactorStringKeys.CommandRedo, "Redo", "Redo", Key.Y, ModifierKeys.Control, null, executeAsync, canExecute);
    public static Command Delete(Action execute, bool canExecute = true) => Create(ReactorStringKeys.CommandDelete, "Delete", "Delete", Key.Delete, ModifierKeys.None, execute, null, canExecute);
    public static Command Delete(Func<Task> executeAsync, bool canExecute = true) => Create(ReactorStringKeys.CommandDelete, "Delete", "Delete", Key.Delete, ModifierKeys.None, null, executeAsync, canExecute);
    public static Command SelectAll(Action execute, bool canExecute = true) => Create(ReactorStringKeys.CommandSelectAll, "Select all", null, Key.A, ModifierKeys.Control, execute, null, canExecute);
    public static Command SelectAll(Func<Task> executeAsync, bool canExecute = true) => Create(ReactorStringKeys.CommandSelectAll, "Select all", null, Key.A, ModifierKeys.Control, null, executeAsync, canExecute);
    public static Command Save(Action execute, bool canExecute = true) => Create(ReactorStringKeys.CommandSave, "Save", "Save", Key.S, ModifierKeys.Control, execute, null, canExecute);
    public static Command Save(Func<Task> executeAsync, bool canExecute = true) => Create(ReactorStringKeys.CommandSave, "Save", "Save", Key.S, ModifierKeys.Control, null, executeAsync, canExecute);
    public static Command Open(Action execute, bool canExecute = true) => Create(ReactorStringKeys.CommandOpen, "Open", "OpenFile", Key.O, ModifierKeys.Control, execute, null, canExecute);
    public static Command Open(Func<Task> executeAsync, bool canExecute = true) => Create(ReactorStringKeys.CommandOpen, "Open", "OpenFile", Key.O, ModifierKeys.Control, null, executeAsync, canExecute);
    public static Command Close(Action execute, bool canExecute = true) => Create(ReactorStringKeys.CommandClose, "Close", null, Key.W, ModifierKeys.Control, execute, null, canExecute);
    public static Command Close(Func<Task> executeAsync, bool canExecute = true) => Create(ReactorStringKeys.CommandClose, "Close", null, Key.W, ModifierKeys.Control, null, executeAsync, canExecute);
    public static Command Share(Action execute, bool canExecute = true) => Create(ReactorStringKeys.CommandShare, "Share", "Share", null, ModifierKeys.None, execute, null, canExecute);
    public static Command Share(Func<Task> executeAsync, bool canExecute = true) => Create(ReactorStringKeys.CommandShare, "Share", "Share", null, ModifierKeys.None, null, executeAsync, canExecute);
    public static Command Play(Action execute, bool canExecute = true) => Create(ReactorStringKeys.CommandPlay, "Play", "Play", null, ModifierKeys.None, execute, null, canExecute);
    public static Command Play(Func<Task> executeAsync, bool canExecute = true) => Create(ReactorStringKeys.CommandPlay, "Play", "Play", null, ModifierKeys.None, null, executeAsync, canExecute);
    public static Command Pause(Action execute, bool canExecute = true) => Create(ReactorStringKeys.CommandPause, "Pause", "Pause", null, ModifierKeys.None, execute, null, canExecute);
    public static Command Pause(Func<Task> executeAsync, bool canExecute = true) => Create(ReactorStringKeys.CommandPause, "Pause", "Pause", null, ModifierKeys.None, null, executeAsync, canExecute);
    public static Command Stop(Action execute, bool canExecute = true) => Create(ReactorStringKeys.CommandStop, "Stop", "Stop", null, ModifierKeys.None, execute, null, canExecute);
    public static Command Stop(Func<Task> executeAsync, bool canExecute = true) => Create(ReactorStringKeys.CommandStop, "Stop", "Stop", null, ModifierKeys.None, null, executeAsync, canExecute);
    public static Command Forward(Action execute, bool canExecute = true) => Create(ReactorStringKeys.CommandForward, "Forward", "Forward", null, ModifierKeys.None, execute, null, canExecute);
    public static Command Forward(Func<Task> executeAsync, bool canExecute = true) => Create(ReactorStringKeys.CommandForward, "Forward", "Forward", null, ModifierKeys.None, null, executeAsync, canExecute);
    public static Command Backward(Action execute, bool canExecute = true) => Create(ReactorStringKeys.CommandBackward, "Backward", "Back", null, ModifierKeys.None, execute, null, canExecute);
    public static Command Backward(Func<Task> executeAsync, bool canExecute = true) => Create(ReactorStringKeys.CommandBackward, "Backward", "Back", null, ModifierKeys.None, null, executeAsync, canExecute);

    private static Command Create(
        string key,
        string fallback,
        string? icon,
        Key? accelerator,
        ModifierKeys modifiers,
        Action? execute,
        Func<Task>? executeAsync,
        bool canExecute)
    {
        return new Command
        {
            Label = ReactorStrings.Get(key, fallback),
            Execute = execute,
            ExecuteAsync = executeAsync,
            CanExecute = canExecute,
            Icon = icon is null ? null : new SymbolIconData(icon),
            Accelerator = accelerator is { } keyValue ? new KeyboardAcceleratorData(keyValue, modifiers) : null,
        };
    }
}
