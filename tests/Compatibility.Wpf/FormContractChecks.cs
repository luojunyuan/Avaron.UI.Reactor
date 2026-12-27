using System.Windows.Controls;
using Avaron.UI.Reactor.Data;

namespace Compatibility;

internal static class FormContractChecks
{
    private sealed class Probe : IValidator
    {
        public int Calls;
        public ValidationMessage? Validate(object? value, string field)
        {
            Calls++;
            return null;
        }
    }

    internal static async Task RunAsync(ReactorHost host)
    {
        var descriptor = new FieldDescriptor
        {
            Name = "name",
            DisplayName = "Display name",
            FieldType = typeof(string),
            GetValue = _ => "Ada",
            Description = "A name",
            Validators = [Validate.Required()]
        };

        var fallback = FormFieldDsl.FormField(descriptor, null!, _ => { });
        Require(fallback.Label == "Display name" && fallback.Required &&
            fallback.FieldName == "name" && fallback.Description == "A name",
            "Descriptor FormField did not preserve metadata.");
        Require(fallback.Content is TextBlockElement { Text: "(null)" },
            "Descriptor FormField did not render the null fallback value.");

        var probe = new Probe();
        var optional = FormFieldDsl.FormField(descriptor with { Validators = [probe] }, "Ada", _ => { });
        Require(!optional.Required && probe.Calls == 0,
            "Building a form must not execute user validators to discover required fields.");

        var registry = new TypeRegistry();
        var resolved = FormFieldDsl.FormField(descriptor, "Ada", _ => { }, registry);
        Require(resolved.Content is TextBoxElement,
            "Descriptor FormField did not resolve the registered string editor.");

        var custom = descriptor with
        {
            Editor = (value, _) => TextBlock($"custom:{value}")
        };
        var customField = FormFieldDsl.FormField(custom, "Ada", _ => { });
        Require(customField.Content is TextBlockElement { Text: "custom:Ada" },
            "Descriptor FormField did not prefer its custom editor.");

        var context = new ValidationContext();
        var messages = new[] { new ValidationMessage("name", "Name is required") };
        Require(!ErrorBubbling.ShouldDisplay(messages, ShowWhen.WhenTouched, ctx: context),
            "Untouched validation messages were displayed.");
        context.MarkTouched("name");
        Require(ErrorBubbling.ShouldDisplay(messages, ShowWhen.WhenTouched, ctx: context),
            "Touched validation messages were hidden.");
        Require(!ErrorBubbling.ShouldDisplay(messages, ShowWhen.Never, ctx: context),
            "ShowWhen.Never displayed a validation message.");
        context.MarkAllTouched();
        Require(ErrorBubbling.ShouldDisplay(messages, ShowWhen.AfterFirstSubmit,
                ctx: context, submitAttempted: true),
            "Submitted validation messages were hidden.");

        var (description, isError) = FormFieldHelpers.GetDescriptionOrError(
            null, "name", "Help", ShowWhen.Always);
        Require(description == "Help" && !isError,
            "A missing validation context did not preserve the description.");
        context.Add(new ValidationMessage("name", "Invalid name"));
        var (error, errorStyle) = FormFieldHelpers.GetDescriptionOrError(
            context, "name", "Help", ShowWhen.Always);
        Require(error == "Invalid name" && errorStyle,
            "Validation error text did not replace the description.");

        var equal = FormFieldDsl.FormField(TextBlock("editor"), label: "Label");
        Element equalAsElement = equal with { };
        Require(equal.Equals(equalAsElement), "FormFieldElement Element equality changed.");

        host.Mount(_ => fallback);
        await host.WaitForIdleAsync();
        Require(host.Content is StackPanel { Children.Count: 3 },
            "Descriptor FormField did not mount its label, editor and description.");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }
}
