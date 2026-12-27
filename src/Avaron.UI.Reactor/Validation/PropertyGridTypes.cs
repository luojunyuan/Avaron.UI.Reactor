using System.Collections.Concurrent;
using System.ComponentModel;
using System.Globalization;
using System.Reflection;
using System.Windows.Media;
using Avaron.UI.Reactor.Controls;
using Avaron.UI.Reactor.Data;

namespace Avaron.UI.Reactor;

/// <summary>Describes editors and decomposition rules for a CLR type.</summary>
public record TypeMetadata
{
    public Func<object, Action<object>, Element>? Editor { get; init; }
    public Func<object, Action<object>, Element>? CompactEditor { get; init; }
    public Func<object, Action<object>, Element>? FullEditor { get; init; }
    public Func<object, IReadOnlyList<FieldDescriptor>>? Decompose { get; init; }
    public Func<object, IReadOnlyDictionary<string, object>, object>? Compose { get; init; }
    public string? DisplayName { get; init; }
}

public record ArrayTypeMetadata : TypeMetadata
{
    public Func<Task<object?>>? CreateElement { get; init; }
}

public enum EditorTier
{
    Standard,
    Compact,
    Full,
}

/// <summary>Maps types to property-grid metadata and standard WPF editors.</summary>
public class TypeRegistry
{
    private readonly Dictionary<Type, TypeMetadata> _metadata = [];
    private readonly Dictionary<Type, Func<object, Element>> _cellRenderers = [];
    private readonly Dictionary<Type, Func<object?, string>> _formatters = [];

    public TypeRegistry Register<T>(TypeMetadata metadata)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        _metadata[typeof(T)] = metadata;
        return this;
    }

    public TypeRegistry RegisterCellRenderer<T>(Func<object, Element> renderer)
    {
        ArgumentNullException.ThrowIfNull(renderer);
        _cellRenderers[typeof(T)] = renderer;
        return this;
    }

    public TypeRegistry RegisterFormatter<T>(Func<object?, string> formatter)
    {
        ArgumentNullException.ThrowIfNull(formatter);
        _formatters[typeof(T)] = formatter;
        return this;
    }

    public Func<object, Element>? GetCellRenderer(Type type)
    {
        ArgumentNullException.ThrowIfNull(type);
        if (_cellRenderers.TryGetValue(type, out var renderer)) return renderer;
        renderer = type switch
        {
            _ when type == typeof(bool) => CellRenderers.CheckMark(),
            _ when type == typeof(DateTime) || type == typeof(DateTimeOffset) || type == typeof(DateOnly)
                => CellRenderers.Date(),
            _ when type == typeof(TimeSpan) || type == typeof(TimeOnly) => CellRenderers.Time(),
            _ when type == typeof(Uri) => CellRenderers.Hyperlink(),
            _ when type == typeof(Color) => CellRenderers.ColorSwatch(),
            _ => null,
        };
        if (renderer is not null) _cellRenderers[type] = renderer;
        return renderer;
    }

    public Func<object?, string>? GetFormatter(Type type) =>
        _formatters.TryGetValue(type, out var formatter) ? formatter : null;

    public Func<object, Action<object>, Element>? ResolveEditor(Type type, EditorTier tier)
    {
        var metadata = Resolve(type);
        return tier switch
        {
            EditorTier.Compact => metadata.CompactEditor ?? metadata.Editor,
            EditorTier.Full => metadata.FullEditor,
            _ => metadata.Editor,
        };
    }

    public TypeMetadata Resolve(Type type)
    {
        ArgumentNullException.ThrowIfNull(type);
        if (_metadata.TryGetValue(type, out var metadata)) return metadata;
        if (type.IsEnum) return EnumMetadata(type);
        if (PrimitiveMetadata(type) is { } primitive) return primitive;
        return ReflectionTypeMetadataProvider.CreateMetadata(type);
    }

    private static TypeMetadata EnumMetadata(Type type)
    {
        var names = Enum.GetNames(type);
        return new TypeMetadata
        {
            Editor = (value, changed) =>
            {
                var index = Array.IndexOf(names, value?.ToString() ?? string.Empty);
                if (index < 0) index = 0;
                return Factories.ComboBox(names, index, selected =>
                    changed(Enum.Parse(type, names[selected], ignoreCase: false)!));
            },
        };
    }

    private static TypeMetadata? PrimitiveMetadata(Type type)
    {
        var nullable = Nullable.GetUnderlyingType(type);
        if (nullable is not null)
        {
            var inner = PrimitiveMetadata(nullable);
            if (inner is not null) return inner;
        }

        if (type == typeof(string)) return new() { Editor = Editors.Text() };
        if (type == typeof(bool))
            return new() { Editor = Editors.Toggle(), CompactEditor = Editors.CheckBox() };
        if (type == typeof(int)) return new() { Editor = Editors.Int() };
        if (type == typeof(long)) return new() { Editor = Editors.Long() };
        if (type == typeof(short)) return new() { Editor = Editors.Number(typeof(short)) };
        if (type == typeof(byte)) return new() { Editor = Editors.Number(typeof(byte)) };
        if (type == typeof(float)) return new() { Editor = Editors.Float() };
        if (type == typeof(double)) return new() { Editor = Editors.Double() };
        if (type == typeof(decimal)) return new() { Editor = Editors.Decimal() };
        if (type == typeof(DateTime)) return new() { Editor = Editors.Date() };
        if (type == typeof(DateTimeOffset)) return new() { Editor = Editors.DateOffset() };
        if (type == typeof(DateOnly)) return new() { Editor = Editors.DateOnly() };
        if (type == typeof(TimeSpan)) return new() { Editor = Editors.TimeSpanEditor() };
        if (type == typeof(TimeOnly)) return new() { Editor = Editors.TimeOnlyEditor() };
        if (type == typeof(Uri)) return new() { Editor = Editors.Uri() };
        if (type == typeof(Color))
            return new() { Editor = Editors.Color(), CompactEditor = Editors.ColorCompact() };
        return null;
    }
}

public static class ReflectionTypeMetadataProvider
{
    private static readonly ConcurrentDictionary<Type, TypeMetadata> Cache = new();

    public static TypeMetadata CreateMetadata(Type type) => Cache.GetOrAdd(type, BuildMetadata);

    public static FieldDescriptor CreateDescriptor(PropertyInfo property, int defaultOrder)
    {
        var hidden = property.GetCustomAttribute<PropertyHiddenAttribute>() is not null ||
                     property.GetCustomAttribute<BrowsableAttribute>()?.Browsable == false;
        if (hidden)
            return new FieldDescriptor { Name = property.Name, FieldType = property.PropertyType,
                GetValue = _ => null, IsReadOnly = true, Order = int.MaxValue };

        var display = property.GetCustomAttribute<PropertyDisplayNameAttribute>()?.Name ??
                      property.GetCustomAttribute<DisplayNameAttribute>()?.DisplayName;
        var category = property.GetCustomAttribute<PropertyCategoryAttribute>()?.Name ??
                       property.GetCustomAttribute<CategoryAttribute>()?.Category;
        var description = property.GetCustomAttribute<PropertyDescriptionAttribute>()?.Text ??
                          property.GetCustomAttribute<DescriptionAttribute>()?.Description;
        var order = property.GetCustomAttribute<PropertyOrderAttribute>()?.Order ?? defaultOrder;
        var readOnly = property.GetCustomAttribute<PropertyReadOnlyAttribute>() is not null ||
                       property.GetCustomAttribute<ReadOnlyAttribute>()?.IsReadOnly == true || !property.CanWrite;
        Func<object, object?, object>? setter = null;
        if (!readOnly && property.SetMethod is not null)
            setter = (owner, value) => { property.SetValue(owner, value); return owner; };

        return new FieldDescriptor
        {
            Name = property.Name,
            DisplayName = display ?? property.Name,
            FieldType = property.PropertyType,
            GetValue = owner => property.GetValue(owner),
            SetValue = setter,
            IsReadOnly = readOnly,
            Category = category,
            Description = description,
            Order = order,
        };
    }

    private static TypeMetadata BuildMetadata(Type type)
    {
        var properties = type.GetProperties(BindingFlags.Instance | BindingFlags.Public)
            .Where(static property => property.GetIndexParameters().Length == 0 && property.CanRead)
            .Select((property, index) => CreateDescriptor(property, index))
            .Where(static descriptor => descriptor.Order != int.MaxValue)
            .OrderBy(static descriptor => descriptor.Order)
            .ThenBy(static descriptor => descriptor.Name, StringComparer.Ordinal)
            .ToArray();
        return new TypeMetadata
        {
            Decompose = _ => properties,
            DisplayName = type.Name,
        };
    }
}
