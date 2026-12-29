using System.Reflection;

namespace Compatibility;

internal static class ReviewElementExtensionsSurface
{
    private static readonly HashSet<string> Known =
    [
        "Command<0>(AppBarButtonData,Command)=AppBarButtonData",
        "CharacterSpacing<0>(RichTextHyperlink,Int32)=RichTextHyperlink",
        "FontFamily<0>(RichTextHyperlink,String)=RichTextHyperlink",
        "FontSize<0>(RichTextHyperlink,Double)=RichTextHyperlink",
        "FontStretch<0>(RichTextHyperlink,FontStretch)=RichTextHyperlink",
        "FontStyle<0>(RichTextHyperlink,FontStyle)=RichTextHyperlink",
        "FontWeight<0>(RichTextHyperlink,FontWeight)=RichTextHyperlink",
        "Foreground<0>(RichTextHyperlink,Brush)=RichTextHyperlink",
        "Foreground<0>(RichTextHyperlink,String)=RichTextHyperlink",
        "IsTabStop<0>(RichTextHyperlink,Boolean)=RichTextHyperlink",
        "IsTextScaleFactorEnabled<0>(RichTextHyperlink,Boolean)=RichTextHyperlink",
        "Language<0>(RichTextHyperlink,String)=RichTextHyperlink",
        "TabIndex<0>(RichTextHyperlink,Int32)=RichTextHyperlink",
        "TextDecorations<0>(RichTextHyperlink,TextDecorations)=RichTextHyperlink",
        "UnderlineStyle<0>(RichTextHyperlink,UnderlineStyle)=RichTextHyperlink",
        "CharacterSpacing<0>(RichTextParagraph,Int32)=RichTextParagraph",
        "FontFamily<0>(RichTextParagraph,String)=RichTextParagraph",
        "FontSize<0>(RichTextParagraph,Double)=RichTextParagraph",
        "FontStretch<0>(RichTextParagraph,FontStretch)=RichTextParagraph",
        "FontStyle<0>(RichTextParagraph,FontStyle)=RichTextParagraph",
        "FontWeight<0>(RichTextParagraph,FontWeight)=RichTextParagraph",
        "Foreground<0>(RichTextParagraph,Brush)=RichTextParagraph",
        "Foreground<0>(RichTextParagraph,String)=RichTextParagraph",
        "HorizontalTextAlignment<0>(RichTextParagraph,TextAlignment)=RichTextParagraph",
        "IsTextScaleFactorEnabled<0>(RichTextParagraph,Boolean)=RichTextParagraph",
        "Language<0>(RichTextParagraph,String)=RichTextParagraph",
        "LineHeight<0>(RichTextParagraph,Double)=RichTextParagraph",
        "LineStackingStrategy<0>(RichTextParagraph,LineStackingStrategy)=RichTextParagraph",
        "Margin<0>(RichTextParagraph,Double,Double)=RichTextParagraph",
        "Margin<0>(RichTextParagraph,Double,Double,Double,Double)=RichTextParagraph",
        "Margin<0>(RichTextParagraph,Double)=RichTextParagraph",
        "TextAlignment<0>(RichTextParagraph,TextAlignment)=RichTextParagraph",
        "TextDecorations<0>(RichTextParagraph,TextDecorations)=RichTextParagraph",
        "TextIndent<0>(RichTextParagraph,Double)=RichTextParagraph",
        "CharacterSpacing<0>(RichTextRun,Int32)=RichTextRun",
        "FlowDirection<0>(RichTextRun,FlowDirection)=RichTextRun",
        "FontFamily<0>(RichTextRun,String)=RichTextRun",
        "FontSize<0>(RichTextRun,Double)=RichTextRun",
        "FontStretch<0>(RichTextRun,FontStretch)=RichTextRun",
        "FontStyle<0>(RichTextRun,FontStyle)=RichTextRun",
        "FontWeight<0>(RichTextRun,FontWeight)=RichTextRun",
        "Foreground<0>(RichTextRun,Brush)=RichTextRun",
        "Foreground<0>(RichTextRun,String)=RichTextRun",
        "IsTextScaleFactorEnabled<0>(RichTextRun,Boolean)=RichTextRun",
        "Language<0>(RichTextRun,String)=RichTextRun",
        "TextDecorations<0>(RichTextRun,TextDecorations)=RichTextRun"
    ];

    private static string TypeName(Type type)
    {
        if (type.IsByRef) return TypeName(type.GetElementType()!) + "&";
        if (type.IsGenericParameter) return "!" + type.GenericParameterPosition;
        if (type.IsGenericType)
        {
            string name = type.Name[..type.Name.IndexOf((char)96)];
            return name + "<" + string.Join(",", type.GetGenericArguments().Select(TypeName)) + ">";
        }
        return type.Name;
    }

    internal static string[] Observe()
    {
        var type = AppDomain.CurrentDomain.GetAssemblies()
            .SelectMany(static assembly =>
            {
                try { return assembly.GetExportedTypes(); }
                catch (ReflectionTypeLoadException ex) { return ex.Types.OfType<Type>(); }
            })
            .Single(t => t.Name == "ElementExtensions" && t.IsAbstract && t.IsSealed);
        var methods = type.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly)
            .Where(m => !m.IsSpecialName)
            .Select(m => m.Name + "<" + m.GetGenericArguments().Length + ">(" +
                string.Join(",", m.GetParameters().Select(p => TypeName(p.ParameterType))) + ")=" + TypeName(m.ReturnType))
            .Where(Known.Contains)
            .Order(StringComparer.Ordinal);
        return ["element-extensions-surface:" + type.Name + "[methods=" + string.Join(";", methods) + "]"];
    }
}
