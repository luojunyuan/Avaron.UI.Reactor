using System.Windows;
using WpfDecorations = System.Windows.TextDecorations;

namespace Avaron.UI.Reactor.Typography;

/// <summary>Combines preview.19 decorations while retaining custom WPF pens and offsets.</summary>
public readonly record struct TextDecorations(TextDecorationCollection? Native)
{
    public static TextDecorations None => default;
    public static TextDecorations Underline => new(WpfDecorations.Underline);
    public static TextDecorations Strikethrough => new(WpfDecorations.Strikethrough);

    public static implicit operator TextDecorations(TextDecorationCollection? native) => new(native);

    public static TextDecorations operator |(TextDecorations left, TextDecorations right)
    {
        if (left.Native is null) return right;
        if (right.Native is null) return left;
        var result = left.Native.Clone();
        foreach (var decoration in right.Native)
            if (!result.Contains(decoration)) result.Add(decoration);
        if (result.CanFreeze) result.Freeze();
        return new(result);
    }
}
