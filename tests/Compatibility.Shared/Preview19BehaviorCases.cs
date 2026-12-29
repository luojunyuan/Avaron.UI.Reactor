using System.Globalization;
using System.Collections;
using System.Reflection;

namespace Compatibility;

internal static class Preview19BehaviorCases
{
    private static string[] _platform = [];

    internal static void SetPlatform(IEnumerable<string> values) => _platform = values.ToArray();

    internal static async Task<string[]> ObserveAsync()
    {
        var first = new TextBlockElement("first");
        var second = new TextBlockElement("second");
        var children = new Element[] { first, second };
        var replacement = new Element[] { second, first };
        var layouts = new Element[]
        {
            new CanvasElement(children),
            new FlexElement(children),
            new GridElement(new GridDefinition([GridSize.Star()], [GridSize.Star()]), children),
            new GroupElement(children),
            new RelativePanelElement(children),
            new StackElement(Orientation.Vertical, children),
            new WrapGridElement(children)
        };

        var values = new List<string>
        {
            "platform:" + string.Join(";", _platform),
            "layouts:" + string.Join(";", layouts.Select(element =>
                Describe(element, first, second, replacement))),
            "frame:" + (new FrameElement().SourcePageType is null),
            "number:" + (new NumberBoxElement { NumberFormatter = null }.NumberFormatter is null),
            "rich:" + ((new RichTextRun("text") { FontFamily = "Arial" }).FontFamily ?? "clear") + ":" +
                ((new RichTextRun("text") { FontFamily = "Arial" }) with { FontFamily = null }).FontFamily,
        };

        values.AddRange(ReviewDataContracts.CultureDifferences());
        var data = await ReviewDataContracts.ObserveAsync();
        values.Add("data:" + string.Join("|", data.Where(value =>
            value.StartsWith("pages:", StringComparison.Ordinal) ||
            value.StartsWith("changes:", StringComparison.Ordinal) ||
            value.StartsWith("disposed:", StringComparison.Ordinal))));
        return values.ToArray();
    }

    private static string Describe(Element element, Element first, Element second, Element[] replacement)
    {
        var children = ReadChildren(element);
        var copy = CloneWithChildren(element, replacement);
        var copiedChildren = ReadChildren(copy);
        return element.GetType().Name + ":" + children.Count + ":" +
            ReferenceEquals(children[0], first) + ":" + ReferenceEquals(copiedChildren[0], second);
    }

    private static IReadOnlyList<Element> ReadChildren(Element element)
    {
        var property = FindProperty(element.GetType(), "Children") ?? FindProperty(element.GetType(), "Items");
        if (property?.GetValue(element) is not IEnumerable values)
            return [];
        return values.Cast<object>().OfType<Element>().ToArray();
    }

    private static Element CloneWithChildren(Element element, Element[] children)
    {
        var cloneMethod = element.GetType().GetMethod("<Clone>$", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        var clone = cloneMethod?.Invoke(element, null) as Element ?? element;
        var property = FindProperty(clone.GetType(), "Children") ?? FindProperty(clone.GetType(), "Items");
        property?.SetValue(clone, children);
        return clone;
    }

    private static PropertyInfo? FindProperty(Type type, string name) => type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
        .Where(property => property.Name == name)
        .OrderByDescending(property => property.DeclaringType == type)
        .FirstOrDefault();
}
