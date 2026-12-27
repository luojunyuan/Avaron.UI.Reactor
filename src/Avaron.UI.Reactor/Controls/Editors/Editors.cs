using System.Globalization;
using System.Windows.Media;
using Avaron.UI.Reactor;
using static Avaron.UI.Reactor.Factories;
using static Avaron.UI.Reactor.Theme;
using WpfColor = System.Windows.Media.Color;

namespace Avaron.UI.Reactor.Controls;

/// <summary>
/// Inline editor factories shared by PropertyGrid and DataGrid columns.
/// Every factory accepts the current value and an object callback so it can be
/// used directly as a <see cref="Data.FieldDescriptor.Editor"/>.
/// </summary>
public static class Editors
{
    public static Func<object, Action<object>, Element> Text(
        string? placeholderText = null,
        int? maxLength = null)
        => (value, onChange) =>
        {
            var editor = TextBox(value?.ToString() ?? string.Empty, onChanged: text => onChange(text),
                placeholderText: placeholderText);
            return maxLength is { } length ? editor.MaxLength(length) : editor;
        };

    public static Func<object, Action<object>, Element> CheckBox()
        => (value, onChange) =>
            Avaron.UI.Reactor.Factories.CheckBox((value as bool?) == true,
                changed => onChange(changed));

    public static Func<object, Action<object>, Element> Toggle(
        string? onContent = null,
        string? offContent = null)
        => (value, onChange) =>
            ToggleSwitch((value as bool?) == true,
                changed => onChange(changed), onContent, offContent);

    public static Func<object, Action<object>, Element> Number(
        Type numberType,
        double? min = null,
        double? max = null,
        double smallChange = 1)
    {
        ArgumentNullException.ThrowIfNull(numberType);
        return (value, onChange) =>
        {
            var editor = NumberBox(ToDouble(value), number => onChange(FromDouble(numberType, number)))
                with { SmallChange = smallChange };
            if (min is { } minimum) editor = editor with { Minimum = minimum };
            if (max is { } maximum) editor = editor with { Maximum = maximum };
            return editor;
        };
    }

    public static Func<object, Action<object>, Element> Int(int? min = null, int? max = null)
        => Number(typeof(int), min, max);

    public static Func<object, Action<object>, Element> Long(long? min = null, long? max = null)
        => Number(typeof(long), min, max);

    public static Func<object, Action<object>, Element> Double(double? min = null, double? max = null)
        => Number(typeof(double), min, max);

    public static Func<object, Action<object>, Element> Decimal(decimal? min = null, decimal? max = null)
        => Number(typeof(decimal), (double?)min, (double?)max);

    public static Func<object, Action<object>, Element> Float(float? min = null, float? max = null)
        => Number(typeof(float), min, max);

    public static Func<object, Action<object>, Element> Date()
        => (value, onChange) =>
        {
            var date = value switch
            {
                DateTime dt => new DateTimeOffset(dt.Kind == DateTimeKind.Unspecified
                    ? DateTime.SpecifyKind(dt, DateTimeKind.Local) : dt),
                DateTimeOffset dto => dto,
                _ => DateTimeOffset.Now,
            };
            return DatePicker(date, picked => onChange(picked.DateTime));
        };

    public static Func<object, Action<object>, Element> DateOffset()
        => (value, onChange) =>
        {
            var date = value is DateTimeOffset dto ? dto : DateTimeOffset.Now;
            return DatePicker(date, picked => onChange(picked));
        };

    public static Func<object, Action<object>, Element> DateOnly()
        => (value, onChange) =>
        {
            var date = value is System.DateOnly only
                ? only
                : System.DateOnly.FromDateTime(DateTime.Today);
            var offset = new DateTimeOffset(date.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
            return DatePicker(offset, picked => onChange(System.DateOnly.FromDateTime(picked.DateTime)));
        };

    public static Func<object, Action<object>, Element> TimeOfDay()
        => (value, onChange) =>
        {
            var time = value switch
            {
                TimeSpan span => span,
                TimeOnly only => only.ToTimeSpan(),
                _ => TimeSpan.Zero,
            };
            return TimePicker(time, picked => onChange(value is TimeOnly
                ? TimeOnly.FromTimeSpan(picked)
                : picked));
        };

    public static Func<object, Action<object>, Element> TimeOnlyEditor()
        => (value, onChange) =>
        {
            var time = value is TimeOnly only ? only : TimeOnly.MinValue;
            return TimePicker(time.ToTimeSpan(), picked => onChange(TimeOnly.FromTimeSpan(picked)));
        };

    public static Func<object, Action<object>, Element> TimeSpanEditor()
        => (value, onChange) =>
        {
            var time = value is TimeSpan span ? span : TimeSpan.Zero;
            return TimePicker(time, picked => onChange(picked));
        };

    public static Func<object, Action<object>, Element> Uri()
        => (value, onChange) =>
        {
            var text = value switch
            {
                System.Uri uri => uri.ToString(),
                null => string.Empty,
                _ => value.ToString() ?? string.Empty,
            };
            return TextBox(text, changed =>
            {
                if (System.Uri.TryCreate(changed, UriKind.RelativeOrAbsolute, out var uri))
                    onChange(uri);
            }, placeholderText: "https://...");
        };

    public static Func<object, Action<object>, Element> Combo<TValue>(IReadOnlyList<TValue> choices)
    {
        ArgumentNullException.ThrowIfNull(choices);
        return (value, onChange) =>
        {
            var names = choices.Select(static choice => choice?.ToString() ?? string.Empty).ToArray();
            var index = IndexOf(choices, value);
            return ComboBox(names, index, selected =>
            {
                if ((uint)selected < (uint)choices.Count)
                    onChange(choices[selected]!);
            });
        };
    }

    public static Func<object, Action<object>, Element> EnumCombo(Type enumType)
    {
        ArgumentNullException.ThrowIfNull(enumType);
        if (!enumType.IsEnum) throw new ArgumentException("The type must be an enum.", nameof(enumType));
        var names = Enum.GetNames(enumType);
        return (value, onChange) =>
        {
            var index = Array.IndexOf(names, value?.ToString() ?? string.Empty);
            if (index < 0) index = 0;
            return ComboBox(names, index, selected =>
            {
                if ((uint)selected < (uint)names.Length)
                    onChange(Enum.Parse(enumType, names[selected]));
            });
        };
    }

    public static Func<object, Action<object>, Element> ColorCompact()
        => (value, onChange) =>
        {
            var color = ToColor(value);
            var hex = ToHexString(color);
            return HStack(6,
                Border(Empty()).Background(ToArgbHex(color)).Width(20).Height(20)
                    .CornerRadius(3).WithBorder(ControlStroke, 1),
                TextBox(hex, text =>
                {
                    if (TryParseColor(text, out var parsed)) onChange(parsed);
                }).Width(110)
            ).VAlign(System.Windows.VerticalAlignment.Center);
        };

    public static Func<object, Action<object>, Element> Color()
        => (value, onChange) =>
            ColorPicker(ToColor(value), color => onChange(color));

    private static int IndexOf<T>(IReadOnlyList<T> choices, object? value)
    {
        for (var index = 0; index < choices.Count; index++)
            if (Equals(choices[index], value)) return index;
        return 0;
    }

    private static double ToDouble(object? value)
    {
        try { return Convert.ToDouble(value ?? 0d, CultureInfo.InvariantCulture); }
        catch (Exception) { return 0d; }
    }

    private static object FromDouble(Type targetType, double value)
    {
        var underlying = Nullable.GetUnderlyingType(targetType) ?? targetType;
        if (underlying == typeof(double)) return value;
        if (underlying == typeof(float)) return (float)value;
        if (underlying == typeof(decimal)) return (decimal)value;
        if (underlying == typeof(int)) return (int)value;
        if (underlying == typeof(long)) return (long)value;
        if (underlying == typeof(short)) return (short)value;
        if (underlying == typeof(byte)) return (byte)value;
        if (underlying == typeof(sbyte)) return (sbyte)value;
        if (underlying == typeof(ushort)) return (ushort)value;
        if (underlying == typeof(uint)) return (uint)value;
        if (underlying == typeof(ulong)) return (ulong)value;
        return Convert.ChangeType(value, underlying, CultureInfo.InvariantCulture)!;
    }

    private static WpfColor ToColor(object? value) => value switch
    {
        WpfColor color => color,
        _ => Colors.Transparent,
    };

    private static string ToHexString(WpfColor color) => $"#{color.R:X2}{color.G:X2}{color.B:X2}";

    private static string ToArgbHex(WpfColor color) => $"#{color.A:X2}{color.R:X2}{color.G:X2}{color.B:X2}";

    private static bool TryParseColor(string text, out WpfColor color)
    {
        color = Colors.Transparent;
        if (string.IsNullOrWhiteSpace(text)) return false;
        var value = text.Trim().TrimStart('#');
        if (value.Length == 3)
            value = string.Concat(value.SelectMany(static c => new[] { c, c }));
        if (value.Length == 6) value = "FF" + value;
        if (value.Length != 8 || !uint.TryParse(value, NumberStyles.HexNumber,
                CultureInfo.InvariantCulture, out var argb)) return false;
        color = WpfColor.FromArgb((byte)(argb >> 24), (byte)(argb >> 16),
            (byte)(argb >> 8), (byte)argb);
        return true;
    }
}
