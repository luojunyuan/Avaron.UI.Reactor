using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Avaron.UI.Reactor.Generators;

[Generator(LanguageNames.CSharp)]
public sealed class WpfControlFactoryGenerator : IIncrementalGenerator
{
    private const string AttributeName = "Avaron.UI.Reactor.GenerateWpfControlFactoryAttribute";
    private const string DependencyPropertyName = "System.Windows.DependencyProperty";

    private static readonly DiagnosticDescriptor InvalidTarget = new(
        "AVARONREACTOR001",
        "Invalid WPF factory target",
        "'{0}' must be a top-level static partial class to receive generated WPF factories",
        "Avaron.UI.Reactor.Generation",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    private static readonly DiagnosticDescriptor InvalidControl = new(
        "AVARONREACTOR002",
        "Invalid WPF control type",
        "'{0}' is not a concrete WPF FrameworkElement with a public parameterless constructor",
        "Avaron.UI.Reactor.Generation",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    private static readonly DiagnosticDescriptor InvalidEvent = new(
        "AVARONREACTOR003",
        "Invalid WPF event",
        "'{0}.{1}' is not a public two-argument event whose arguments derive from System.EventArgs",
        "Avaron.UI.Reactor.Generation",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    private static readonly DiagnosticDescriptor DuplicateFactoryName = new(
        "AVARONREACTOR004",
        "Duplicate WPF factory name",
        "Factory method name '{0}' is declared more than once on '{1}'",
        "Avaron.UI.Reactor.Generation",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var targets = context.SyntaxProvider.ForAttributeWithMetadataName(
                AttributeName,
                static (node, _) => node is ClassDeclarationSyntax,
                static (attributeContext, _) => attributeContext.TargetSymbol as INamedTypeSymbol)
            .Where(static symbol => symbol is not null)
            .Collect();

        context.RegisterSourceOutput(targets, static (productionContext, symbols) =>
            Generate(productionContext, symbols));
    }

    private static void Generate(SourceProductionContext context, ImmutableArray<INamedTypeSymbol?> symbols)
    {
        var seen = new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default);
        foreach (var symbol in symbols)
        {
            if (symbol is null || !seen.Add(symbol))
            {
                continue;
            }

            if (!symbol.IsStatic || !symbol.IsPartial() || symbol.ContainingType is not null)
            {
                context.ReportDiagnostic(Diagnostic.Create(InvalidTarget, symbol.Locations.FirstOrDefault(), symbol.ToDisplayString()));
                continue;
            }

            var factories = new List<FactorySpec>();
            var methodNames = new HashSet<string>(StringComparer.Ordinal);
            foreach (var attribute in symbol.GetAttributes().Where(static attribute =>
                         attribute.AttributeClass?.ToDisplayString() == AttributeName))
            {
                var control = attribute.ConstructorArguments.Length > 0
                    ? attribute.ConstructorArguments[0].Value as INamedTypeSymbol
                    : null;
                var methodName = attribute.ConstructorArguments.Length > 1
                    ? attribute.ConstructorArguments[1].Value as string
                    : null;

                if (control is null || string.IsNullOrWhiteSpace(methodName) || !IsValidControl(control))
                {
                    context.ReportDiagnostic(Diagnostic.Create(
                        InvalidControl,
                        attribute.ApplicationSyntaxReference?.GetSyntax(context.CancellationToken).GetLocation(),
                        control?.ToDisplayString() ?? "<missing control type>"));
                    continue;
                }

                if (!methodNames.Add(methodName!))
                {
                    context.ReportDiagnostic(Diagnostic.Create(
                        DuplicateFactoryName,
                        attribute.ApplicationSyntaxReference?.GetSyntax(context.CancellationToken).GetLocation(),
                        methodName,
                        symbol.ToDisplayString()));
                    continue;
                }

                var events = GetStringArray(attribute, "Events");
                var include = GetStringArray(attribute, "IncludeProperties");
                var exclude = new HashSet<string>(GetStringArray(attribute, "ExcludeProperties"), StringComparer.Ordinal);
                var properties = GetDependencyProperties(control)
                    .Where(property => include.Count == 0 || include.Contains(property.Name, StringComparer.Ordinal))
                    .Where(property => !exclude.Contains(property.Name))
                    .ToList();

                if (include.Count > 0)
                {
                    var surfacedNames = new HashSet<string>(properties.Select(static property => property.Name), StringComparer.Ordinal);
                    foreach (var propertyName in include)
                    {
                        if (!surfacedNames.Add(propertyName) || exclude.Contains(propertyName))
                        {
                            continue;
                        }

                        var property = GetSettableProperty(control, propertyName);
                        if (property is not null)
                        {
                            properties.Add(property);
                        }
                    }
                }

                var eventSpecs = new List<EventSpec>();
                foreach (var eventName in events)
                {
                    var eventSpec = TryGetEvent(control, eventName);
                    if (eventSpec is null)
                    {
                        context.ReportDiagnostic(Diagnostic.Create(
                            InvalidEvent,
                            attribute.ApplicationSyntaxReference?.GetSyntax(context.CancellationToken).GetLocation(),
                            control.ToDisplayString(),
                            eventName));
                        continue;
                    }

                    eventSpecs.Add(eventSpec);
                }

                factories.Add(new FactorySpec(control, methodName!, properties, eventSpecs));
            }

            if (factories.Count == 0)
            {
                continue;
            }

            var source = BuildSource(symbol, factories);
            var hintName = Sanitize(symbol.ToDisplayString()) + ".WpfFactories.g.cs";
            context.AddSource(hintName, SourceText.From(source, Encoding.UTF8));
        }
    }

    private static bool IsValidControl(INamedTypeSymbol control)
    {
        if (control.IsAbstract || control.TypeKind != TypeKind.Class)
        {
            return false;
        }

        if (!control.InstanceConstructors.Any(static constructor =>
                constructor.Parameters.Length == 0 && constructor.DeclaredAccessibility == Accessibility.Public))
        {
            return false;
        }

        for (var current = control; current is not null; current = current.BaseType)
        {
            if (current.ToDisplayString() == "System.Windows.FrameworkElement")
            {
                return true;
            }
        }

        return false;
    }

    private static List<PropertySpec> GetDependencyProperties(INamedTypeSymbol control)
    {
        var result = new List<PropertySpec>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        for (var current = control; current is not null; current = current.BaseType)
        {
            foreach (var field in current.GetMembers().OfType<IFieldSymbol>())
            {
                if (field.DeclaredAccessibility != Accessibility.Public ||
                    !field.IsStatic ||
                    field.Type.ToDisplayString() != DependencyPropertyName ||
                    !field.Name.EndsWith("Property", StringComparison.Ordinal))
                {
                    continue;
                }

                var propertyName = field.Name.Substring(0, field.Name.Length - "Property".Length);
                if (!seen.Add(propertyName))
                {
                    continue;
                }

                var property = current.GetMembers(propertyName).OfType<IPropertySymbol>()
                    .FirstOrDefault(static candidate =>
                        !candidate.IsStatic &&
                        !candidate.IsIndexer &&
                        candidate.Parameters.Length == 0 &&
                        candidate.GetMethod?.DeclaredAccessibility == Accessibility.Public &&
                        candidate.SetMethod?.DeclaredAccessibility == Accessibility.Public);

                if (property is null || property.Type.TypeKind is TypeKind.Pointer or TypeKind.FunctionPointer or TypeKind.Error)
                {
                    continue;
                }

                result.Add(new PropertySpec(propertyName, current, property.Type, IsDependencyProperty: true));
            }
        }

        result.Sort(static (left, right) => StringComparer.Ordinal.Compare(left.Name, right.Name));
        return result;
    }

    private static PropertySpec? GetSettableProperty(INamedTypeSymbol control, string name)
    {
        for (var current = control; current is not null; current = current.BaseType)
        {
            var property = current.GetMembers(name).OfType<IPropertySymbol>()
                .FirstOrDefault(static candidate =>
                    !candidate.IsStatic &&
                    !candidate.IsIndexer &&
                    candidate.Parameters.Length == 0 &&
                    candidate.GetMethod?.DeclaredAccessibility == Accessibility.Public &&
                    candidate.SetMethod?.DeclaredAccessibility == Accessibility.Public);
            if (property is not null &&
                property.Type.TypeKind is not (TypeKind.Pointer or TypeKind.FunctionPointer or TypeKind.Error))
            {
                return new PropertySpec(property.Name, current, property.Type, IsDependencyProperty: false);
            }
        }

        return null;
    }

    private static EventSpec? TryGetEvent(INamedTypeSymbol control, string name)
    {
        IEventSymbol? @event = null;
        INamedTypeSymbol? eventOwner = null;
        for (var current = control; current is not null; current = current.BaseType)
        {
            @event = current.GetMembers(name).OfType<IEventSymbol>()
                .FirstOrDefault(static candidate => candidate.DeclaredAccessibility == Accessibility.Public);
            if (@event is not null)
            {
                eventOwner = current;
                break;
            }
        }

        if (@event?.Type is not INamedTypeSymbol delegateType || eventOwner is null ||
            delegateType.DelegateInvokeMethod is not { Parameters.Length: 2 } invoke)
        {
            return null;
        }

        var eventArgs = invoke.Parameters[1].Type;
        if (!DerivesFromEventArgs(eventArgs) ||
            eventArgs.TypeKind is TypeKind.Pointer or TypeKind.FunctionPointer or TypeKind.Error)
        {
            return null;
        }

        return new EventSpec(name, eventOwner, eventArgs);
    }

    private static bool DerivesFromEventArgs(ITypeSymbol type)
    {
        for (var current = type as INamedTypeSymbol; current is not null; current = current.BaseType)
        {
            if (current.ToDisplayString() == "System.EventArgs")
            {
                return true;
            }
        }

        return false;
    }

    private static List<string> GetStringArray(AttributeData attribute, string name)
    {
        var value = attribute.NamedArguments.FirstOrDefault(pair => pair.Key == name).Value;
        if (value.Kind != TypedConstantKind.Array)
        {
            return new List<string>();
        }

        return value.Values
            .Where(static item => item.Value is string)
            .Select(static item => (string)item.Value!)
            .ToList();
    }

    private static string BuildSource(INamedTypeSymbol symbol, IReadOnlyList<FactorySpec> factories)
    {
        var builder = new StringBuilder();
        builder.AppendLine("// <auto-generated />");
        builder.AppendLine("#nullable enable");
        var ns = symbol.ContainingNamespace.IsGlobalNamespace
            ? null
            : symbol.ContainingNamespace.ToDisplayString();
        if (ns is not null)
        {
            builder.Append("namespace ").Append(ns).AppendLine(";");
            builder.AppendLine();
        }

        builder.Append("public static partial class ").Append(symbol.Name).AppendLine();
        builder.AppendLine("{");
        foreach (var factory in factories)
        {
            EmitFactory(builder, factory);
        }
        builder.AppendLine("}");
        return builder.ToString();
    }

    // See upstream WrapperGenerator.InferSlots (#1797). WPF also uses object for
    // icon presenters. Keep native object arguments and append the richer overloads
    // at the end so existing positional factory calls still work.
    private static string? ElementParameter(FactorySpec factory, PropertySpec property)
    {
        var name = property.Name;
        bool Ends(params string[] suffixes) => suffixes.Any(s => name.EndsWith(s, StringComparison.Ordinal));
        if (property.Type.SpecialType == SpecialType.System_Object)
        {
            if (name is "CommandParameter" or "Tag" or "Value" or "DataContext" ||
                name.StartsWith("Selected", StringComparison.Ordinal) ||
                Ends("Source", "Item", "Items", "Value", "Parameter", "Template", "TemplateSelector", "Style"))
                return null;
            if (name is not ("Description" or "Title" or "Subtitle") &&
                !name.StartsWith("Placeholder", StringComparison.Ordinal) &&
                !Ends("Header", "Footer", "Content", "Icon") &&
                GetSettableProperty(factory.Control, name + "Template")?.Type.ToDisplayString().TrimEnd('?') != "System.Windows.DataTemplate")
                return null;
        }
        else
        {
            if (name.IndexOf("Target", StringComparison.Ordinal) >= 0 || Ends("Owner", "Parent", "Source"))
                return null;
            var type = property.Type;
            while (type is not null && type.ToDisplayString().TrimEnd('?') != "System.Windows.UIElement")
                type = type.BaseType;
            if (type is null) return null;
        }

        var alternate = name + (Ends("Content") ? "Element" : "Content");
        for (var t = factory.Control; t is not null; t = t.BaseType)
            if (t.GetMembers(alternate).Length > 0) return null;
        return ToCamelCase(alternate);
    }

    private static void EmitFactory(StringBuilder builder, FactorySpec factory)
    {
        var controlName = factory.Control.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
        var parameterLines = new List<string>
        {
            "global::System.Collections.Generic.IEnumerable<global::Avaron.UI.Reactor.Element>? children = null",
            "global::Avaron.UI.Reactor.Ref<global::System.Windows.FrameworkElement?>? elementRef = null",
            "[global::System.Runtime.CompilerServices.CallerFilePath] string sourceFilePath = \"\"",
            "[global::System.Runtime.CompilerServices.CallerLineNumber] int sourceLine = 0"
        };
        parameterLines.AddRange(factory.Events.Select(@event =>
            "global::System.Action<" + controlName + ", " + TypeName(@event.EventArgs) + ">? on" + @event.Name + " = null"));
        parameterLines.AddRange(factory.Properties.Select(property =>
            NullableParameterType(property.Type) + " " + ToCamelCase(property.Name) + " = null"));

        var slots = factory.Properties.Select(p => (Property: p, Name: ElementParameter(factory, p)))
            .Where(p => p.Name is not null).ToDictionary(p => p.Property, p => p.Name!);
        foreach (var slot in slots.Values)
            parameterLines.Add("global::Avaron.UI.Reactor.Element? " + slot + " = null");

        builder.Append("    public static global::Avaron.UI.Reactor.NativeControlElement ")
            .Append(factory.MethodName).AppendLine("(");
        for (var index = 0; index < parameterLines.Count; index++)
        {
            builder.Append("        ").Append(parameterLines[index]);
            if (index < parameterLines.Count - 1)
            {
                builder.Append(',');
            }
            builder.AppendLine();
        }

        builder.AppendLine(")");
        builder.AppendLine("    {");
        builder.AppendLine("        var properties = new global::System.Collections.Generic.List<global::Avaron.UI.Reactor.WpfDependencyPropertyValue>();");
        builder.AppendLine("        var clrProperties = new global::System.Collections.Generic.List<global::Avaron.UI.Reactor.WpfClrPropertyValue>();");
        foreach (var property in factory.Properties)
        {
            var parameter = ToCamelCase(property.Name);
            var isNullableValue = property.Type.IsValueType &&
                property.Type.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T;
            var collection = property.IsDependencyProperty ? "properties" : "clrProperties";
            var propertyExpression = property.IsDependencyProperty
                ? TypeName(property.Owner) + "." + property.Name + "Property"
                : "typeof(" + TypeName(property.Owner) + ").GetProperty(nameof(" + TypeName(property.Owner) + "." + property.Name + "))!";
            var valueExpression = isNullableValue ? parameter + ".Value" : parameter;

            if (slots.TryGetValue(property, out var slot))
            {
                builder.Append("        if (").Append(slot).Append(" is not null || ").Append(parameter).AppendLine(" is not null)");
                builder.Append("            ").Append(collection).Append(".Add(new(")
                    .Append(propertyExpression).Append(", global::Avaron.UI.Reactor.WpfElementSlot.From(")
                    .Append(slot).Append(", ").Append(parameter).AppendLine(")));");
            }
            else if (property.Type.IsValueType && !isNullableValue)
            {
                builder.Append("        if (").Append(parameter).AppendLine(".HasValue)");
                builder.Append("            ").Append(collection).Append(".Add(new(")
                    .Append(propertyExpression).Append(", ").Append(valueExpression).AppendLine("));");
            }
            else
            {
                builder.Append("        if (").Append(parameter).AppendLine(" is not null)");
                builder.Append("            ").Append(collection).Append(".Add(new(")
                    .Append(propertyExpression).Append(", ").Append(valueExpression).AppendLine("));");
            }
        }

        builder.AppendLine("        var events = new global::System.Collections.Generic.List<global::Avaron.UI.Reactor.WpfEventHandler>();");
        foreach (var @event in factory.Events)
        {
            builder.Append("        if (on").Append(@event.Name).AppendLine(" is not null)");
            builder.Append("            events.Add(new(")
                .Append("typeof(").Append(TypeName(@event.Owner)).Append(").GetEvent(nameof(")
                .Append(TypeName(@event.Owner)).Append('.').Append(@event.Name).Append("))!, (target, args) => on")
                .Append(@event.Name).Append("((").Append(controlName).Append(")target, (")
                .Append(TypeName(@event.EventArgs)).AppendLine(")args))); ");
        }

        builder.Append("        return new(typeof(").Append(controlName)
            .AppendLine("), properties, clrProperties, events, children is null ? global::System.Array.Empty<global::Avaron.UI.Reactor.Element>() : global::System.Linq.Enumerable.ToArray(children))")
            .AppendLine("        {")
            .AppendLine("            FrameworkElementRef = elementRef,")
            .AppendLine("            Source = new global::Avaron.UI.Reactor.Diagnostics.SourceLocation(sourceFilePath, sourceLine)")
            .AppendLine("        };");
        builder.AppendLine("    }");
        builder.AppendLine();
    }

    private static string NullableParameterType(ITypeSymbol type)
    {
        var name = TypeName(type);
        if (type.IsValueType)
        {
            return type.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T
                ? name
                : "global::System.Nullable<" + name + ">";
        }

        return name.EndsWith("?", StringComparison.Ordinal) ? name : name + "?";
    }

    private static string TypeName(ITypeSymbol type) =>
        type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat.WithMiscellaneousOptions(
            SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier));

    private static string ToCamelCase(string value) =>
        value.Length == 0 ? value : char.ToLowerInvariant(value[0]) + value.Substring(1);

    private static string Sanitize(string value)
    {
        var builder = new StringBuilder(value.Length);
        foreach (var character in value)
        {
            builder.Append(char.IsLetterOrDigit(character) ? character : '_');
        }
        return builder.ToString();
    }

    private sealed record FactorySpec(
        INamedTypeSymbol Control,
        string MethodName,
        IReadOnlyList<PropertySpec> Properties,
        IReadOnlyList<EventSpec> Events);

    private sealed record PropertySpec(string Name, INamedTypeSymbol Owner, ITypeSymbol Type, bool IsDependencyProperty);

    private sealed record EventSpec(
        string Name,
        INamedTypeSymbol Owner,
        ITypeSymbol EventArgs);
}

internal static class SymbolExtensions
{
    public static bool IsPartial(this INamedTypeSymbol symbol) =>
        symbol.DeclaringSyntaxReferences.Any(static reference =>
            reference.GetSyntax() is ClassDeclarationSyntax declaration &&
            declaration.Modifiers.Any(SyntaxKind.PartialKeyword));
}
