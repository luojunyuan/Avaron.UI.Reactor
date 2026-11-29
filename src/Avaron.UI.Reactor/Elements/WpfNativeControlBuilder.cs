using System.Reflection;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Shell;

namespace Avaron.UI.Reactor;

/// <summary>A WPF binding description that can be compared as part of an immutable element.</summary>
public sealed record WpfBindingValue(
    string? Path,
    BindingMode Mode = BindingMode.Default,
    Type? AncestorType = null,
    bool RelativeToSelf = false,
    string? StringFormat = null,
    UpdateSourceTrigger UpdateSourceTrigger = UpdateSourceTrigger.Default,
    string? ElementName = null,
    bool RelativeToTemplatedParent = false,
    IValueConverter? Converter = null,
    object? ConverterParameter = null,
    int Delay = 0,
    IReadOnlyList<ValidationRule>? ValidationRules = null)
{
    internal bool Matches(BindingBase? candidate)
    {
        if (candidate is not Binding binding ||
            !StringComparer.Ordinal.Equals(binding.Path?.Path, Path) ||
            binding.Mode != Mode ||
            !StringComparer.Ordinal.Equals(binding.StringFormat, StringFormat) ||
            binding.UpdateSourceTrigger != UpdateSourceTrigger ||
            !Equals(binding.Converter, Converter) ||
            !Equals(binding.ConverterParameter, ConverterParameter) ||
            binding.Delay != Delay ||
            !MatchesSource(binding) ||
            !binding.ValidationRules.SequenceEqual(ValidationRules ?? Array.Empty<ValidationRule>()))
        {
            return false;
        }

        return true;
    }

    internal Binding CreateBinding()
    {
        var binding = new Binding(Path)
        {
            Mode = Mode,
            StringFormat = StringFormat,
            UpdateSourceTrigger = UpdateSourceTrigger,
            Converter = Converter,
            ConverterParameter = ConverterParameter,
            Delay = Delay
        };

        if (ValidationRules is not null)
        {
            foreach (var validationRule in ValidationRules)
            {
                binding.ValidationRules.Add(validationRule);
            }
        }

        if (!string.IsNullOrWhiteSpace(ElementName))
        {
            binding.ElementName = ElementName;
        }
        else if (RelativeToSelf)
        {
            binding.RelativeSource = new RelativeSource(RelativeSourceMode.Self);
        }
        else if (RelativeToTemplatedParent)
        {
            binding.RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent);
        }
        else if (AncestorType is not null)
        {
            binding.RelativeSource = new RelativeSource(RelativeSourceMode.FindAncestor, AncestorType, 1);
        }

        return binding;
    }

    private bool MatchesSource(Binding binding)
    {
        if (!string.IsNullOrWhiteSpace(ElementName))
        {
            return StringComparer.Ordinal.Equals(binding.ElementName, ElementName) &&
                binding.RelativeSource is null && binding.Source is null;
        }

        var source = binding.RelativeSource;
        if (RelativeToSelf)
        {
            return string.IsNullOrWhiteSpace(binding.ElementName) && binding.Source is null &&
                source?.Mode == RelativeSourceMode.Self;
        }

        if (RelativeToTemplatedParent)
        {
            return string.IsNullOrWhiteSpace(binding.ElementName) && binding.Source is null &&
                source?.Mode == RelativeSourceMode.TemplatedParent;
        }

        if (AncestorType is not null)
        {
            return string.IsNullOrWhiteSpace(binding.ElementName) && binding.Source is null &&
                source?.Mode == RelativeSourceMode.FindAncestor && source.AncestorType == AncestorType &&
                source.AncestorLevel == 1;
        }

        return string.IsNullOrWhiteSpace(binding.ElementName) && binding.Source is null && source is null;
    }
}

/// <summary>References an application or theme resource from a generated WPF element.</summary>
public sealed record WpfResourceValue(object Key, bool IsDynamic = false);

/// <summary>A property assignment expressed by its WPF property name.</summary>
public readonly record struct WpfNamedProperty(string Name, object? Value);

/// <summary>
/// Creates native WPF control elements from a control type and named property assignments.
/// This is used by the Gallery's markup-to-C# conversion and is also useful for controls
/// that do not have a dedicated generated factory method.
/// </summary>
public static class WpfNativeControlBuilder
{
    public static WpfNamedProperty Set(string name, object? value) => new(name, value);

    public static Type? GetPropertyType(Type controlType, string propertyName) =>
        WpfPropertyResolver.FindDependencyProperty(controlType, propertyName)?.PropertyType ??
        WpfPropertyResolver.FindClrProperty(controlType, propertyName)?.PropertyType;

    public static DependencyProperty? GetDependencyProperty(Type controlType, string propertyName) =>
        WpfPropertyResolver.FindDependencyProperty(controlType, propertyName);

    public static WpfEventHandler On<TControl, TEventArgs>(
        string name,
        Action<TControl, TEventArgs> callback)
        where TControl : FrameworkElement
        where TEventArgs : EventArgs
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(callback);
        return On(typeof(TControl), name, (target, args) => callback((TControl)target, (TEventArgs)args));
    }

    public static WpfEventHandler On(
        Type controlType,
        string name,
        Action<FrameworkElement, EventArgs> callback)
    {
        ArgumentNullException.ThrowIfNull(controlType);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(callback);
        var eventInfo = FindEvent(controlType, name) ??
            throw new ArgumentException($"WPF event '{name}' could not be resolved on '{controlType.FullName}'.", nameof(name));
        return new WpfEventHandler(eventInfo, callback);
    }

    public static NativeControlElement Create(
        Type controlType,
        IEnumerable<WpfNamedProperty>? properties = null,
        IEnumerable<Element?>? children = null,
        IEnumerable<WpfEventHandler>? events = null,
        IReadOnlyList<GridLength>? gridRows = null,
        IReadOnlyList<GridLength>? gridColumns = null,
        Element? header = null,
        IReadOnlyDictionary<object, object?>? resources = null,
        IReadOnlyList<WpfInlineSpec>? inlines = null)
    {
        ArgumentNullException.ThrowIfNull(controlType);
        if (!typeof(FrameworkElement).IsAssignableFrom(controlType))
        {
            throw new ArgumentException($"'{controlType.FullName}' is not a WPF FrameworkElement.", nameof(controlType));
        }

        var dependencyProperties = new List<WpfDependencyPropertyValue>();
        var clrProperties = new List<WpfClrPropertyValue>();
        foreach (var assignment in properties ?? [])
        {
            var dependencyProperty = WpfPropertyResolver.FindDependencyProperty(controlType, assignment.Name);
            if (dependencyProperty is not null)
            {
                dependencyProperties.Add(new WpfDependencyPropertyValue(dependencyProperty, assignment.Value));
                continue;
            }

            var property = WpfPropertyResolver.FindClrProperty(controlType, assignment.Name);
            if (property is null)
            {
                throw new ArgumentException(
                    $"WPF property '{assignment.Name}' could not be resolved on '{controlType.FullName}'.",
                    nameof(properties));
            }

            clrProperties.Add(new WpfClrPropertyValue(property, assignment.Value));
        }

        return new NativeControlElement(
            controlType,
            dependencyProperties,
            clrProperties,
            events?.ToArray() ?? [],
            children?.OfType<Element>().ToArray() ?? [])
        {
            GridRows = gridRows,
            GridColumns = gridColumns,
            HeaderElement = header,
            Resources = resources,
            Inlines = inlines
        };
    }

    public static NativeControlElement Create<TControl>(
        IEnumerable<WpfNamedProperty>? properties = null,
        IEnumerable<Element?>? children = null,
        IEnumerable<WpfEventHandler>? events = null,
        IReadOnlyList<GridLength>? gridRows = null,
        IReadOnlyList<GridLength>? gridColumns = null,
        Element? header = null,
        IReadOnlyDictionary<object, object?>? resources = null,
        IReadOnlyList<WpfInlineSpec>? inlines = null)
        where TControl : FrameworkElement, new() =>
        Create(typeof(TControl), properties, children, events, gridRows, gridColumns, header, resources, inlines);

    private static EventInfo? FindEvent(Type controlType, string name)
    {
        for (var current = controlType; current is not null; current = current.BaseType)
        {
            if (current.GetEvent(name, BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly) is { } @event)
            {
                return @event;
            }
        }

        return null;
    }
}

internal static class WpfPropertyResolver
{
    private static readonly Dictionary<string, Type> AttachedOwners = new(StringComparer.Ordinal)
    {
        [nameof(Grid)] = typeof(Grid),
        [nameof(Canvas)] = typeof(Canvas),
        [nameof(DockPanel)] = typeof(DockPanel),
        [nameof(Panel)] = typeof(Panel),
        [nameof(AutomationProperties)] = typeof(AutomationProperties),
        [nameof(KeyboardNavigation)] = typeof(KeyboardNavigation),
        [nameof(ToolTipService)] = typeof(ToolTipService),
        [nameof(WindowChrome)] = typeof(WindowChrome),
        [nameof(TextElement)] = typeof(TextElement),
        [nameof(FrameworkElement)] = typeof(FrameworkElement),
        ["FlexPanel"] = typeof(Layout.FlexPanel)
    };

    private static readonly Dictionary<(Type Type, string Name), DependencyProperty?> DependencyPropertyCache = [];
    private static readonly Dictionary<(Type Type, string Name), PropertyInfo?> ClrPropertyCache = [];
    private static readonly object CacheLock = new();

    public static DependencyProperty? FindDependencyProperty(Type targetType, string name)
    {
        lock (CacheLock)
        {
            if (DependencyPropertyCache.TryGetValue((targetType, name), out var cached))
            {
                return cached;
            }
        }

        var ownerType = targetType;
        var propertyName = name;
        var separator = name.LastIndexOf('.');
        if (separator >= 0)
        {
            var ownerName = name[..separator];
            propertyName = name[(separator + 1)..];
            if (AttachedOwners.TryGetValue(ownerName, out var attachedOwner))
            {
                ownerType = attachedOwner;
            }
            else
            {
                ownerType = ResolveKnownWpfType(ownerName) ?? targetType;
            }
        }

        DependencyProperty? result = null;
        for (var current = ownerType; current is not null; current = current.BaseType)
        {
            var field = current.GetField(
                propertyName + "Property",
                BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly);
            if (field?.GetValue(null) is DependencyProperty dependencyProperty)
            {
                result = dependencyProperty;
                break;
            }
        }

        lock (CacheLock)
        {
            DependencyPropertyCache[(targetType, name)] = result;
        }

        return result;
    }

    public static PropertyInfo? FindClrProperty(Type targetType, string name)
    {
        lock (CacheLock)
        {
            if (ClrPropertyCache.TryGetValue((targetType, name), out var cached))
            {
                return cached;
            }
        }

        var ownerType = targetType;
        var propertyName = name;
        var separator = name.LastIndexOf('.');
        if (separator >= 0)
        {
            var ownerName = name[..separator];
            propertyName = name[(separator + 1)..];
            ownerType = AttachedOwners.TryGetValue(ownerName, out var attachedOwner)
                ? attachedOwner
                : ResolveKnownWpfType(ownerName) ?? targetType;
        }

        var property = ownerType.GetProperty(
            propertyName,
            BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static);
        if (property?.SetMethod?.IsPublic != true)
        {
            property = null;
        }

        lock (CacheLock)
        {
            ClrPropertyCache[(targetType, name)] = property;
        }

        return property;
    }

    private static Type? ResolveKnownWpfType(string shortName)
    {
        var controlType = typeof(Control).Assembly.GetType("System.Windows.Controls." + shortName, throwOnError: false);
        if (controlType is not null)
        {
            return controlType;
        }

        return shortName switch
        {
            "AutomationProperties" => typeof(AutomationProperties),
            "KeyboardNavigation" => typeof(KeyboardNavigation),
            "ToolTipService" => typeof(ToolTipService),
            "WindowChrome" => typeof(WindowChrome),
            "TextElement" => typeof(TextElement),
            "FrameworkElement" => typeof(FrameworkElement),
            _ => null
        };
    }
}
