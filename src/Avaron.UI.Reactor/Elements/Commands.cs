using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Avaron.UI.Reactor;

public abstract record AppBarItemBase
{
    /// <summary>Source location stamped by generated factories when available.</summary>
    public Diagnostics.SourceLocation? CallSite { get; init; }
    public virtual bool IsEnabled { get; init; } = true;
    internal abstract Element Build();
}
public sealed record AppBarButtonData(string Label, Action? OnClick = null, string? Icon = null) : AppBarItemBase
{
    public override bool IsEnabled { get => base.IsEnabled; init => base.IsEnabled = value; }
    public IconData? IconElement { get; init; }
    public KeyboardAcceleratorData[]? KeyboardAccelerators { get; init; }
    public string? AccessKey { get; init; }
    public string? Description { get; init; }
    internal override Element Build() =>
        ApplyMetadata((IconElement ?? (Icon is null ? null : Factories.SymbolIcon(Icon))) is { } image
            ? Factories.Button(Factories.HStack(4, Factories.Icon(image), Factories.TextBlock(Label)), OnClick)
            : Factories.Button(Label, OnClick)).IsEnabled(IsEnabled);

    private Element ApplyMetadata(Element element)
    {
        if (Description is { } description)
            element = element.ToolTip(description).HelpText(description);
        if (AccessKey is { } accessKey)
            element = element.AccessKey(accessKey);
        return element;
    }
}
public sealed record AppBarSeparatorData : AppBarItemBase
{
    internal override Element Build() => Factories.Separator();
}
public sealed record AppBarToggleButtonData(string Label, bool IsChecked = false,
    Action<bool>? OnIsCheckedChanged = null, string? Icon = null) : AppBarItemBase
{
    public IconData? IconElement { get; init; }
    public override bool IsEnabled { get => base.IsEnabled; init => base.IsEnabled = value; }
    internal override Element Build() =>
        (IconElement ?? (Icon is null ? null : Factories.SymbolIcon(Icon))) is not { } image
            ? Factories.ToggleButton(Label, IsChecked, OnIsCheckedChanged).IsEnabled(IsEnabled)
            : Factories.ToggleButton(Factories.HStack(4, Factories.Icon(image), Factories.TextBlock(Label)),
                IsChecked, OnIsCheckedChanged).IsEnabled(IsEnabled);
}

public enum CommandBarDefaultLabelPosition
{
    Bottom,
    Right,
}

public sealed record CommandBarElement(AppBarItemBase[]? PrimaryCommands = null, AppBarItemBase[]? SecondaryCommands = null) : WpfElement
{
    public CommandBarDefaultLabelPosition DefaultLabelPosition { get; init; } = CommandBarDefaultLabelPosition.Bottom;
    public Element? Content { get; init; }
    public bool IsOpen { get; init; }

    public override IReadOnlyList<Element> Children => [
        .. (PrimaryCommands ?? []).Select(x => x.Build().Local(ToolBar.OverflowModeProperty, OverflowMode.AsNeeded)),
        .. (SecondaryCommands ?? []).Select(x => x.Build().Local(ToolBar.OverflowModeProperty, OverflowMode.Always)),
        .. (Content is { } content ? new[] { content } : Array.Empty<Element>())
    ];
    internal override FrameworkElement Create() => new ToolBar();
    internal override void Patch(FrameworkElement control, Element? previous) => ToolBarTray.SetIsLocked(control, true);
}

public sealed record CommandHostElement(Command[] Commands, Element Child) : WpfElement
{
    public override IReadOnlyList<Element> Children => [Child];
    internal override FrameworkElement Create() => new Border();
    private void HandleKey(object sender, KeyEventArgs args)
    {
        var key = args.Key == System.Windows.Input.Key.System ? args.SystemKey : args.Key;
        foreach (var command in Commands)
        {
            if (!command.IsEnabled || command.Accelerator is not { } accelerator ||
                accelerator.Key != key || accelerator.Modifiers != Keyboard.Modifiers) continue;
            Factories.InvokeCommand(command);
            args.Handled = true;
            return;
        }
    }
    internal override void Patch(FrameworkElement control, Element? previous)
    {
        if (previous is CommandHostElement prior) control.PreviewKeyDown -= prior.HandleKey;
        control.PreviewKeyDown += HandleKey;
    }
    internal override void Release(FrameworkElement control) => control.PreviewKeyDown -= HandleKey;
}

public static partial class Factories
{
    internal static async void InvokeCommand(Command command)
    {
        if (!command.IsEnabled) return;
        if (command.ExecuteAsync is { } run) await run();
        else command.Execute?.Invoke();
    }
    public static KeyboardAcceleratorData Accelerator(Key key, ModifierKeys modifiers = ModifierKeys.None) => new(key, modifiers);
    public static KeyboardAcceleratorData Accelerator(VirtualKey key, VirtualKeyModifiers modifiers = VirtualKeyModifiers.None)
    {
        var mapped = ModifierKeys.None;
        if (modifiers.HasFlag(VirtualKeyModifiers.Control)) mapped |= ModifierKeys.Control;
        if (modifiers.HasFlag(VirtualKeyModifiers.Menu)) mapped |= ModifierKeys.Alt;
        if (modifiers.HasFlag(VirtualKeyModifiers.Shift)) mapped |= ModifierKeys.Shift;
        if (modifiers.HasFlag(VirtualKeyModifiers.Windows)) mapped |= ModifierKeys.Windows;
        return new KeyboardAcceleratorData(KeyInterop.KeyFromVirtualKey((int)key), mapped);
    }
    public static ButtonElement Button(Command command) => Button(command.Label).Command(command);
    public static RepeatButtonElement RepeatButton(Command command) =>
        RepeatButton(command.Label, () => InvokeCommand(command)).IsEnabled(command.IsEnabled);
    public static ToggleButtonElement ToggleButton(Command command, bool isChecked = false) =>
        ToggleButton(command.Label, isChecked, _ => InvokeCommand(command)).IsEnabled(command.IsEnabled);
    public static HyperlinkButtonElement HyperlinkButton(Command command) =>
        HyperlinkButton(command.Label, onClick: () => InvokeCommand(command)).IsEnabled(command.IsEnabled);
    public static MenuFlyoutItemData MenuItem(Command command) =>
        new(command.Label, () => InvokeCommand(command))
        {
            IconElement = command.Icon, Description = command.Description, IsEnabled = command.IsEnabled,
            AccessKey = command.AccessKey, KeyboardAccelerators = command.Accelerator is { } key ? [key] : null
        };
    public static MenuFlyoutItemData MenuItem<T>(Command<T> command, T parameter) => MenuItem(new Command
    {
        Label = command.Label, CanExecute = command.IsEnabled, Description = command.Description,
        Execute = () => command.Execute?.Invoke(parameter),
        ExecuteAsync = command.ExecuteAsync is { } run ? () => run(parameter) : null,
        Accelerator = command.Accelerator, AccessKey = command.AccessKey, Icon = command.Icon
    });
    public static CommandHostElement CommandHost(Command[] commands, Element child) => new(commands, child);
    public static AppBarButtonData AppBarButton(Command command) =>
        new(command.Label, () => InvokeCommand(command))
        {
            IsEnabled = command.IsEnabled,
            IconElement = command.Icon,
            AccessKey = command.AccessKey,
            Description = command.Description,
            KeyboardAccelerators = command.Accelerator is { } accelerator ? [accelerator] : null,
        };
    public static AppBarButtonData AppBarButton(string label, Action? onClick = null, string? icon = null) =>
        new(label, onClick, icon);
    public static AppBarToggleButtonData AppBarToggleButton(string label, bool isChecked = false,
        Action<bool>? onIsCheckedChanged = null, string? icon = null) => new(label, isChecked, onIsCheckedChanged, icon);
    public static AppBarSeparatorData AppBarSeparator() => new();
    public static CommandBarElement CommandBar(AppBarItemBase[]? primaryCommands = null, AppBarItemBase[]? secondaryCommands = null) =>
        new(primaryCommands, secondaryCommands);

    public static Thickness Thick(double uniform) => new(uniform);
    public static Thickness Thick(double horizontal, double vertical) => new(horizontal, vertical, horizontal, vertical);
    public static Thickness Thick(double left, double top, double right, double bottom) => new(left, top, right, bottom);
}

public static partial class ElementExtensions
{
    public static AppBarButtonData Command(this AppBarButtonData element, Command command)
    {
        ArgumentNullException.ThrowIfNull(command);
        return element with
        {
            Label = command.Label,
            OnClick = () => Factories.InvokeCommand(command),
            IsEnabled = command.IsEnabled,
            IconElement = command.Icon,
            AccessKey = command.AccessKey,
            Description = command.Description,
            KeyboardAccelerators = command.Accelerator is { } accelerator ? [accelerator] : null,
        };
    }

    public static ButtonElement Command(this ButtonElement el, Command command)
    {
        ArgumentNullException.ThrowIfNull(command);
        var button = el with
        {
            Label = command.Label,
            OnClick = null,
            IsEnabled = command.IsEnabled,
            Command = command,
        };
        if (command.Description is { } description) button = button.ToolTip(description).HelpText(description);
        if (command.AccessKey is { } access) button = button.AccessKey(access);
        if (command.Icon is { } icon)
            button = button with { ContentElement = Factories.HStack(4, Factories.Icon(icon), Factories.TextBlock(command.Label)) };
        return button;
    }
}

public sealed partial class RenderContext
{
    private sealed class Execution
    {
        internal bool Busy;
        internal bool Debouncing;
        internal CancellationTokenSource Lifetime = new();
    }

    private (Execution State, Action<Func<Task>?, Action?, int> Run) UseExecution()
    {
        var state = UseMemo(() => new Execution());
        UseEffect(() => () =>
        {
            state.Lifetime.Cancel();
            state.Lifetime.Dispose();
        });
        async void Run(Func<Task>? asyncAction, Action? action, int debounceMs)
        {
            if (state.Busy || state.Debouncing || state.Lifetime.IsCancellationRequested) return;
            var token = state.Lifetime.Token;
            state.Busy = asyncAction is not null;
            state.Debouncing = debounceMs > 0;
            var delay = state.Debouncing ? Task.Delay(debounceMs, token) : Task.CompletedTask;
            requestRender();
            try
            {
                if (asyncAction is not null) await asyncAction();
                else action?.Invoke();
            }
            finally
            {
                state.Busy = false;
                if (!delay.IsCompleted && !token.IsCancellationRequested) requestRender();
                try { await delay; }
                catch (OperationCanceledException) when (token.IsCancellationRequested) { }
                state.Debouncing = false;
                if (!token.IsCancellationRequested) requestRender();
            }
        }
        return (state, Run);
    }

    public Command UseCommand(Command command)
    {
        var (state, run) = UseExecution();
        if (command.DebounceHandled || command.ExecuteAsync is null && command.DebounceMs <= 0) return command;
        return command with
        {
            Execute = () => { if (command.IsEnabled) run(command.ExecuteAsync, command.Execute, command.DebounceMs); },
            ExecuteAsync = null, IsExecuting = state.Busy, IsDebouncing = state.Debouncing, DebounceHandled = true
        };
    }

    public Command<T> UseCommand<T>(Command<T> command)
    {
        var (state, run) = UseExecution();
        if (command.DebounceHandled || command.ExecuteAsync is null && command.DebounceMs <= 0) return command;
        return command with
        {
            Execute = arg =>
            {
                if (command.IsEnabled)
                    run(command.ExecuteAsync is { } task ? () => task(arg) : null,
                        () => command.Execute?.Invoke(arg), command.DebounceMs);
            },
            ExecuteAsync = null, IsExecuting = state.Busy, IsDebouncing = state.Debouncing, DebounceHandled = true
        };
    }
}

public abstract partial class Component
{
    protected Command UseCommand(Command command) => Hooks.UseCommand(command);
    protected Command<T> UseCommand<T>(Command<T> command) => Hooks.UseCommand(command);
}
