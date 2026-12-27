using Avaron.UI.Reactor.Data;
using System.Windows;

namespace Avaron.UI.Reactor;

public delegate Element CategoryTemplate(string name, bool isExpanded,
    Action<bool> onExpandedChanged, Element[] children);
public delegate Element PropertyRowTemplate(FieldDescriptor descriptor,
    Element label, Element editor, int indentLevel);
public delegate Element PropertyLabelTemplate(FieldDescriptor descriptor, int indentLevel);
public delegate Element ArrayItemTemplate(int index, string summary, bool isExpanded,
    Action<bool> onExpandedChanged, Action? onMoveUp, Action? onMoveDown, Action? onRemove);
public delegate Element ArrayToolbarTemplate(string propertyName, int count, Func<Task>? onAdd);

/// <summary>Props for the WPF property grid component.</summary>
public record PropertyGridElement : Element
{
    public object Target { get; init; } = new object();
    public TypeRegistry Registry { get; init; } = new();
    public Action<object>? OnRootChanged { get; init; }
    public Func<FieldDescriptor, bool>? Filter { get; init; }
    public bool ShowSearch { get; init; }
    public CategoryTemplate? CategoryTemplate { get; init; }
    public PropertyRowTemplate? PropertyRowTemplate { get; init; }
    public PropertyLabelTemplate? PropertyLabelTemplate { get; init; }
    public ArrayItemTemplate? ArrayItemTemplate { get; init; }
    public ArrayToolbarTemplate? ArrayToolbarTemplate { get; init; }
}

public static class PropertyGridElementExtensions
{
    public static PropertyGridElement RootChanged(this PropertyGridElement element,
        Action<object> handler) => element with { OnRootChanged = handler };
}

public static partial class Factories
{
    /// <summary>Creates a WPF property editor for an object's public properties.</summary>
    public static ComponentElement<PropertyGridElement> PropertyGrid(
        object target,
        TypeRegistry registry,
        Action<object>? onRootChanged = null)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(registry);
        return Component<PropertyGridComponent, PropertyGridElement>(new PropertyGridElement
        {
            Target = target,
            Registry = registry,
            OnRootChanged = onRootChanged,
        });
    }
}

public static class PropertyGridFactories
{
    public static ComponentElement<PropertyGridElement> PropertyGrid(
        object target,
        TypeRegistry registry,
        Action<object>? onRootChanged = null) =>
        Factories.PropertyGrid(target, registry, onRootChanged);
}

/// <summary>Default labels and rows used by PropertyGridComponent.</summary>
public static class PropertyGridDefaults
{
    public static Element PropertyLabelTemplate(FieldDescriptor descriptor, int indentLevel)
    {
        var label = descriptor.DisplayName ?? descriptor.Name;
        return Factories.TextBlock(new string(' ', indentLevel * 2) + label)
            .Width(160).VerticalAlignment(VerticalAlignment.Center);
    }

    public static Element PropertyRowTemplate(FieldDescriptor descriptor,
        Element label, Element editor, int indentLevel) =>
        Factories.HStack(8, label, editor).Margin(2, 2, 2, 2);

    public static Element ArrayToolbarTemplate(string propertyName, int count, Func<Task>? onAdd) =>
        Factories.TextBlock($"{propertyName} ({count})");

    public static Element ArrayItemTemplate(int index, string summary, bool isExpanded,
        Action<bool> onExpandedChanged, Action? onMoveUp, Action? onMoveDown, Action? onRemove) =>
        Factories.TextBlock($"[{index}] {summary}");
}

/// <summary>Renders and edits reflected properties through the WPF element DSL.</summary>
public sealed class PropertyGridComponent : Component<PropertyGridElement>
{
    public override Element Render()
    {
        var (_, refresh) = UseReducer(0);
        var target = Props.Target;
        if (target is null) return Factories.TextBlock("No properties to display");

        var metadata = Props.Registry.Resolve(target.GetType());
        var descriptors = metadata.Decompose?.Invoke(target) ?? Array.Empty<FieldDescriptor>();
        if (Props.Filter is not null)
            descriptors = descriptors.Where(Props.Filter).ToArray();
        if (descriptors.Count == 0)
            return Factories.TextBlock("No properties to display");

        var rowTemplate = Props.PropertyRowTemplate ?? PropertyGridDefaults.PropertyRowTemplate;
        var labelTemplate = Props.PropertyLabelTemplate ?? PropertyGridDefaults.PropertyLabelTemplate;
        var rows = new List<Element>();
        foreach (var descriptor in descriptors.OrderBy(static d => d.Order).ThenBy(static d => d.Name, StringComparer.Ordinal))
        {
            var value = descriptor.GetValue(target);
            var editor = BuildEditor(target, descriptor, value, Props.Registry, refresh);
            var label = labelTemplate(descriptor, 0);
            rows.Add(rowTemplate(descriptor, label, editor, 0));
        }
        return Factories.VStack(rows.ToArray());
    }

    private Element BuildEditor(object target, FieldDescriptor descriptor, object? value,
        TypeRegistry registry, Action<Func<int, int>> refresh)
    {
        var factory = descriptor.Editor ?? registry.ResolveEditor(descriptor.FieldType, EditorTier.Standard);
        if (factory is null || descriptor.IsReadOnly || descriptor.SetValue is null)
            return Factories.TextBlock(descriptor.FormatValue?.Invoke(value) ?? value?.ToString() ?? "(null)");

        var current = value ?? DefaultValue(descriptor.FieldType);
        return factory(current!, newValue =>
        {
            var owner = descriptor.SetValue(target, newValue);
            if (!ReferenceEquals(owner, target)) Props.OnRootChanged?.Invoke(owner);
            refresh(value => value + 1);
        });
    }

    private static object? DefaultValue(Type type) =>
        Nullable.GetUnderlyingType(type) is not null || !type.IsValueType
            ? null : Activator.CreateInstance(type);
}
