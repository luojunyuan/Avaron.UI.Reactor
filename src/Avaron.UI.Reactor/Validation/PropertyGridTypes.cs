using System.Collections.Concurrent;
using System.ComponentModel;
using System.Globalization;
using System.Reflection;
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

    public Func<object, Element>? GetCellRenderer(Type type) =>
        _cellRenderers.TryGetValue(type, out var renderer) ? renderer : null;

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

        if (type == typeof(string))
            return new() { Editor = (value, changed) => Factories.TextBox(value?.ToString() ?? string.Empty, s => changed(s)) };
        if (type == typeof(bool))
            return new() { Editor = (value, changed) => Factories.CheckBox(value is true, b => changed(b), "") };
        if (type == typeof(int)) return Number(type, 0);
        if (type == typeof(long)) return Number(type, 0L);
        if (type == typeof(short)) return Number(type, (short)0);
        if (type == typeof(byte)) return Number(type, (byte)0);
        if (type == typeof(float)) return Number(type, 0f);
        if (type == typeof(double)) return Number(type, 0d);
        if (type == typeof(decimal)) return Number(type, 0m);
        if (type == typeof(DateTime))
            return new() { Editor = (value, changed) => Factories.DatePicker(ToDate(value), d => changed(d.DateTime)) };
        if (type == typeof(DateTimeOffset))
            return new() { Editor = (value, changed) => Factories.DatePicker(ToDate(value), d => changed(d)) };
        if (type == typeof(Uri))
            return new() { Editor = (value, changed) => Factories.TextBox(value?.ToString() ?? string.Empty, s =>
            {
                Uri.TryCreate(s, UriKind.Absolute, out var uri);
                changed(uri!);
            }) };
        return null;
    }

    private static TypeMetadata Number(Type type, object zero) => new()
    {
        Editor = (value, changed) => Factories.NumberBox(ToDouble(value, zero), number => changed(ConvertNumber(number, type))),
    };

    private static DateTimeOffset ToDate(object? value) => value switch
    {
        DateTimeOffset dto => dto,
        DateTime dt => new DateTimeOffset(dt),
        _ => DateTimeOffset.Now,
    };

    private static double ToDouble(object? value, object zero)
    {
        try { return Convert.ToDouble(value ?? zero, CultureInfo.InvariantCulture); }
        catch { return Convert.ToDouble(zero, CultureInfo.InvariantCulture); }
    }

    private static object ConvertNumber(double value, Type type) =>
        type == typeof(int) ? (int)Math.Round(value) :
        type == typeof(long) ? (long)Math.Round(value) :
        type == typeof(short) ? (short)Math.Round(value) :
        type == typeof(byte) ? (byte)Math.Round(value) :
        type == typeof(float) ? (float)value :
        type == typeof(decimal) ? (decimal)value : value;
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
