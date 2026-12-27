using System.ComponentModel;

namespace Avaron.UI.Reactor.Data;

/// <summary>Describes one editable property in a reflected object.</summary>
public record FieldDescriptor
{
    public string Name { get; init; } = string.Empty;
    public string? DisplayName { get; init; }
    public Type FieldType { get; init; } = typeof(object);
    public required Func<object, object?> GetValue { get; init; }
    public Func<object, object?, object>? SetValue { get; init; }
    public bool IsReadOnly { get; init; }
    public string? Category { get; init; }
    public string? Description { get; init; }
    public int Order { get; init; }
    public Func<object, Action<object>, Element>? Editor { get; init; }
    public IReadOnlyList<IValidator>? Validators { get; init; }
    public IReadOnlyList<IAsyncValidator>? AsyncValidators { get; init; }
    public double? Width { get; init; }
    public double? MinWidth { get; init; }
    public double? MaxWidth { get; init; }
    public double? Flex { get; init; }
    public bool Sortable { get; init; } = true;
    public bool Filterable { get; init; } = true;
    public PinPosition Pin { get; init; } = PinPosition.None;
    public Func<object, Element>? CellRenderer { get; init; }
    public Func<object?, string>? FormatValue { get; init; }
}

// Kept in the data namespace to match the shared descriptor used by form and grid APIs.
public sealed class PropertyCategoryAttribute(string name) : Attribute
{
    public string Name { get; } = name;
}

public sealed class PropertyDescriptionAttribute(string text) : Attribute
{
    public string Text { get; } = text;
}

public sealed class PropertyDisplayNameAttribute(string name) : Attribute
{
    public string Name { get; } = name;
}

public sealed class PropertyEditorAttribute(Type editorType) : Attribute
{
    public Type EditorType { get; } = editorType;
}

public sealed class PropertyHiddenAttribute : Attribute;
public sealed class PropertyReadOnlyAttribute : Attribute;
public sealed class PropertyOrderAttribute(int order) : Attribute
{
    public int Order { get; } = order;
}
