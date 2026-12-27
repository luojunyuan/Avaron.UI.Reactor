using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using Avaron.UI.Reactor.Core.V1Protocol;
using Avaron.UI.Reactor.Core.V1Protocol.Descriptor;

namespace Avaron.UI.Reactor.Core;

public static class CommandBindings
{
    public static void Invoke(Command command)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (command.Execute is not null)
            command.Execute();
        else if (command.ExecuteAsync is not null)
            _ = command.ExecuteAsync();
    }

    public static Delegate? EffectiveCallback(Delegate? userCallback, Command? command)
    {
        if (userCallback is not null)
            return userCallback;
        if (command is null)
            return null;
        return command.Execute is not null ? command.Execute : command.ExecuteAsync;
    }

    public static ControlDescriptor<TElement, TControl> BindCommand<TElement, TControl>(
        this ControlDescriptor<TElement, TControl> descriptor, Func<TElement, Command?> getCommand,
        bool applyDescription = true)
        where TElement : Element where TControl : Control, new()
    {
        ArgumentNullException.ThrowIfNull(descriptor);
        ArgumentNullException.ThrowIfNull(getCommand);

        return descriptor.ImperativeBridged(Mount, Update, Unmount);

        void Mount(MountContext context, TControl control, TElement element)
        {
            control.PreviewKeyDown += InvokeAccelerator;
            Apply(control, null, getCommand(element));
        }

        void Update(UpdateContext context, TControl control, TElement previous, TElement current)
        {
            Apply(control, getCommand(previous), getCommand(current));
        }

        void Unmount(UnmountContext context, TControl control)
        {
            control.PreviewKeyDown -= InvokeAccelerator;
            if (V1Protocol.ProtocolState.Get(control).Current is TElement previous)
                Apply(control, getCommand(previous), null);
        }

        void InvokeAccelerator(object sender, KeyEventArgs args)
        {
            var control = (TControl)sender;
            if (V1Protocol.ProtocolState.Get(control).Current is not TElement element ||
                getCommand(element) is not { IsEnabled: true, Accelerator: { } accelerator } command)
                return;

            var key = args.Key == Key.System ? args.SystemKey : args.Key;
            if (key == accelerator.Key && Keyboard.Modifiers == accelerator.Modifiers)
            {
                Factories.InvokeCommand(command);
                args.Handled = true;
            }
        }

        void Apply(TControl control, Command? previous, Command? next)
        {
            if (Equals(previous, next))
                return;
            if (next is null)
            {
                control.ClearValue(UIElement.IsEnabledProperty);
                if (applyDescription)
                {
                    control.ClearValue(ToolTipService.ToolTipProperty);
                    control.ClearValue(AutomationProperties.HelpTextProperty);
                }
                control.ClearValue(AutomationProperties.AccessKeyProperty);
                return;
            }

            control.IsEnabled = next.IsEnabled;
            if (applyDescription)
            {
                control.ToolTip = next.Description;
                AutomationProperties.SetHelpText(control, next.Description ?? string.Empty);
            }
            AutomationProperties.SetAccessKey(control, next.AccessKey ?? string.Empty);
        }
    }
}
