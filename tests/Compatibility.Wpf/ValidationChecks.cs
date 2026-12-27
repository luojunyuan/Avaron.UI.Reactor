using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using ReactorComponent = Avaron.UI.Reactor.Component;
using WpfButton = System.Windows.Controls.Button;

namespace Compatibility;

internal static class ValidationChecks
{
    internal static async Task RunAsync(ReactorHost host)
    {
        ValidationCase.Context = null;
        host.Mount(new ValidationCase());
        await Settle();

        var context = ValidationCase.Context ?? throw new Exception("UseValidationContext did not create a context.");
        if (!context.RegisteredFields.Contains("name") || !context.HasError("name") || context.IsValid())
            throw new Exception("Required validation did not publish its initial error.");

        if (host.Content is not Panel root)
            throw new Exception("Validation form did not render a panel.");
        var textBox = Find<TextBox>(root).SingleOrDefault() ??
            throw new Exception("Validation form did not render its editor.");
        textBox.Text = "Ada";
        await Settle();
        if (context.HasError("name") || !context.IsDirty("name"))
            throw new Exception("Validation did not clear after changing the field.");

        textBox.RaiseEvent(new RoutedEventArgs(UIElement.LostFocusEvent));
        await Settle();
        if (!context.IsTouched("name"))
            throw new Exception("FormField did not mark the field touched on blur.");

        textBox.Text = string.Empty;
        await Settle();
        var submit = Find<WpfButton>(root).SingleOrDefault() ??
            throw new Exception("Validation form did not render Submit.");
        submit.RaiseEvent(new RoutedEventArgs(WpfButton.ClickEvent));
        await Settle();
        if (!context.SubmitAttempted || !context.HasError("name"))
            throw new Exception("Submit did not mark fields touched and revalidate.");

        var direct = new ValidationContext();
        ValidationReconciler.ValidateField(direct, "age", 4, [Validate.Range(5, 10, "range")]);
        if (!direct.HasError("age") || direct.GetMessages("age")[0].Code != "RANGE")
            throw new Exception("ValidationReconciler.ValidateField failed.");
        ValidationReconciler.ValidateField(direct, "age", 7, [Validate.Range(5, 10, "range")]);
        if (direct.HasError("age"))
            throw new Exception("ValidationReconciler did not replace an old verdict.");

        await ValidationReconciler.ValidateFieldAsync(
            direct, "remote", "x", [Validate.MustAsync<string>(static _ => Task.FromResult(false), "remote")]);
        if (!direct.HasError("remote"))
            throw new Exception("Async validator did not publish its result.");

        var rule = ValidationRuleDsl.ValidationRule(static () => false, "rule", "ruleField");
        rule.Evaluate(direct);
        if (!direct.HasError("ruleField"))
            throw new Exception("ValidationRule did not publish its result.");

        // The hook owns its Changed subscription. Once the component leaves the tree,
        // mutating its old context must not repaint or throw through the disposed host.
        host.Mount(new TextBlockCase());
        await Settle();
        context.MarkAllTouched();
        await Settle();
        if (host.Content is not TextBlock { Text: "validation-unmounted" })
            throw new Exception("ValidationContext subscription survived component unmount.");

        var settings = new PropertyGridSettings();
        host.Mount(new PropertyGridCase(settings));
        await Settle();
        var editors = host.Content is DependencyObject visual
            ? Find<TextBox>(visual).ToArray()
            : Array.Empty<TextBox>();
        if (editors.Length < 2)
            throw new Exception("PropertyGrid did not render reflected editors.");
        editors[0].Text = "Grace";
        await Settle();
        if (settings.Name != "Grace")
            throw new Exception("PropertyGrid did not write the string property.");
        editors[1].Text = "42";
        await Settle();
        if (settings.Age != 42)
            throw new Exception("PropertyGrid did not write the numeric property.");

        await CheckFocusAndAnnounce(host);
    }

    private static async Task CheckFocusAndAnnounce(ReactorHost host)
    {
        FocusCase.Manager = null;
        FocusCase.Announcer = null;
        host.Mount(new FocusCase());
        await Settle();

        var manager = FocusCase.Manager ?? throw new Exception("UseFocus did not create a manager.");
        if (manager.Fields.SequenceEqual(new[] { "first", "second" }) == false)
            throw new Exception("Focus metadata did not register fields in render order.");

        if (host.Content is not DependencyObject visual)
            throw new Exception("Focus form did not render a visual root.");
        var editors = Find<TextBox>(visual).ToArray();
        if (editors.Length != 2)
            throw new Exception("Focus form did not render both editors.");
        manager.FocusField("first");
        manager.FocusNext("first");
        manager.SetSubmitHandler(() => FocusCase.Submitted++);
        manager.FocusNext("second");
        if (FocusCase.Submitted != 1)
            throw new Exception("FocusNext did not invoke submit after the last field.");

        var announcer = FocusCase.Announcer ?? throw new Exception("UseAnnounce did not create a handle.");
        announcer.Announce("Saved", assertive: true);
        var region = Find<TextBlock>(visual).FirstOrDefault(static text => text.Text == "Saved") ??
            throw new Exception("Announce region did not mount.");
        if (region.Text != "Saved" ||
            AutomationProperties.GetLiveSetting(region) != AutomationLiveSetting.Assertive)
            throw new Exception("Announce did not update its live region.");

        // The element extension stores attached metadata and registers without a mount.
        var direct = Factories.TextBox("x").FocusMeta(manager, "direct");
        if (direct.GetFocus()?.Manager is not { } same || !ReferenceEquals(same, manager) ||
            !manager.Fields.Contains("direct", StringComparer.Ordinal))
            throw new Exception("FocusMeta did not expose its attached registration.");
    }

    private static async Task Settle() => await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

    private static IEnumerable<T> Find<T>(DependencyObject node) where T : DependencyObject
    {
        if (node is T match)
        {
            yield return match;
            yield break;
        }
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(node); i++)
            foreach (var child in Find<T>(VisualTreeHelper.GetChild(node, i)))
                yield return child;
    }

    private sealed class ValidationCase : ReactorComponent
    {
        internal static ValidationContext? Context;

        public override Element Render()
        {
            var context = UseValidationContext();
            Context = context;
            var (value, setValue) = UseState(string.Empty);
            var editor = TextBox(value, setValue).Validate("name", value, Validate.Required());
            return VStack(
                FormFieldDsl.FormField(editor, label: "Name", required: true, description: "Your name"),
                Button("Submit", context.MarkAllTouched));
        }
    }

    private sealed class TextBlockCase : ReactorComponent
    {
        public override Element Render() => TextBlock("validation-unmounted");
    }

    private sealed class PropertyGridSettings
    {
        public string Name { get; set; } = "Ada";
        public int Age { get; set; } = 7;
    }

    private sealed class PropertyGridCase(PropertyGridSettings settings) : ReactorComponent
    {
        public override Element Render() => Factories.PropertyGrid(settings, new TypeRegistry());
    }

    private sealed class FocusCase : ReactorComponent
    {
        internal static FocusManager? Manager;
        internal static AnnounceHandle? Announcer;
        internal static int Submitted;

        public override Element Render()
        {
            var manager = UseFocus();
            var announcer = UseAnnounce();
            Manager = manager;
            Announcer = announcer;
            manager.Register("first");
            manager.Register("second");
            return Factories.VStack(
                announcer.Region,
                Factories.TextBox("first").Focus(manager, "first"),
                Factories.TextBox("second").Focus(manager, "second"));
        }
    }
}
