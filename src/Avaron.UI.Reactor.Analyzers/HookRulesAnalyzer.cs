using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Avaron.UI.Reactor.Analyzers;

/// <summary>Reports hook calls whose position or lifetime is unsafe for the Avaron render loop.</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class HookRulesAnalyzer : DiagnosticAnalyzer
{
    public const string ConditionalHookId = "AVARONREACTORHOOK001";
    public const string HookOutsideRenderId = "AVARONREACTORHOOK002";
    public const string AsyncEffectId = "AVARONREACTORHOOK003";

    private static readonly DiagnosticDescriptor ConditionalHookRule = new(
        ConditionalHookId,
        "Hook called conditionally",
        "Hook '{0}' is inside a {1}; call every hook in the same order on every render",
        "Avaron.UI.Reactor.Hooks",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "Hooks use positional slots. A conditional hook call changes the slot order and can associate state with the wrong hook.");

    private static readonly DiagnosticDescriptor HookOutsideRenderRule = new(
        HookOutsideRenderId,
        "Hook called outside Render",
        "Hook '{0}' must run from Component.Render or a custom hook method whose name starts with 'Use'",
        "Avaron.UI.Reactor.Hooks",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "Hook state is available only while a component render pass is active.");

    private static readonly DiagnosticDescriptor AsyncEffectRule = new(
        AsyncEffectId,
        "UseEffect callback is async void",
        "UseEffect does not await async callbacks; start a Task from a synchronous effect and return cancellation cleanup",
        "Avaron.UI.Reactor.Hooks",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "UseEffect accepts synchronous callbacks. An async lambda becomes async void and can outlive the mounted component.");

    private static readonly ImmutableHashSet<string> HookNames = ImmutableHashSet.Create(
        "UseState", "UseReducer", "UseEffect", "UseMemo", "UseCallback", "UseRef", "UseContext", "UseResource", "UseMutation",
        "UseElementRef", "UseFocus", "UseAnnounce");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        ImmutableArray.Create(ConditionalHookRule, HookOutsideRenderRule, AsyncEffectRule);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(AnalyzeInvocation, SyntaxKind.InvocationExpression);
    }

    private static void AnalyzeInvocation(SyntaxNodeAnalysisContext context)
    {
        var invocation = (InvocationExpressionSyntax)context.Node;
        if (context.SemanticModel.GetSymbolInfo(invocation).Symbol is not IMethodSymbol method ||
            !HookNames.Contains(method.Name) ||
            !IsComponentType(method.ContainingType))
        {
            return;
        }

        var enclosingMethod = invocation.Ancestors().OfType<MethodDeclarationSyntax>().FirstOrDefault();
        var enclosingSymbol = enclosingMethod is null
            ? null
            : context.SemanticModel.GetDeclaredSymbol(enclosingMethod);
        if (enclosingSymbol is null || !IsHookContext(enclosingSymbol))
        {
            context.ReportDiagnostic(Diagnostic.Create(HookOutsideRenderRule, invocation.GetLocation(), method.Name));
            return;
        }

        if (invocation.Ancestors().OfType<AnonymousFunctionExpressionSyntax>().Any())
        {
            context.ReportDiagnostic(Diagnostic.Create(HookOutsideRenderRule, invocation.GetLocation(), method.Name));
            return;
        }

        var boundary = enclosingMethod!;
        if (FindConditionalAncestor(invocation, boundary) is { } conditional)
        {
            context.ReportDiagnostic(Diagnostic.Create(ConditionalHookRule, invocation.GetLocation(), method.Name, conditional));
        }

        if (method.Name == "UseEffect" && invocation.ArgumentList.Arguments.FirstOrDefault()?.Expression is AnonymousFunctionExpressionSyntax effect &&
            !effect.AsyncKeyword.IsKind(SyntaxKind.None))
        {
            context.ReportDiagnostic(Diagnostic.Create(AsyncEffectRule, effect.GetLocation()));
        }
    }

    private static bool IsComponentType(INamedTypeSymbol? type)
    {
        for (var current = type; current is not null; current = current.BaseType)
        {
            if (current.ToDisplayString() == "Avaron.UI.Reactor.Component")
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsHookContext(IMethodSymbol method)
    {
        var isRender = method.Name == "Render" && method.IsOverride;
        var isCustomHook = method.Name.StartsWith("Use", System.StringComparison.Ordinal);
        return (isRender || isCustomHook) && IsComponentType(method.ContainingType);
    }

    private static string? FindConditionalAncestor(SyntaxNode invocation, SyntaxNode boundary)
    {
        foreach (var ancestor in invocation.Ancestors())
        {
            if (ancestor == boundary)
            {
                break;
            }

            var kind = ancestor switch
            {
                IfStatementSyntax => "if branch",
                ForStatementSyntax or ForEachStatementSyntax or ForEachVariableStatementSyntax => "loop",
                WhileStatementSyntax or DoStatementSyntax => "loop",
                SwitchStatementSyntax or SwitchExpressionSyntax => "switch",
                SwitchExpressionArmSyntax or CatchClauseSyntax or FinallyClauseSyntax => "conditional branch",
                ConditionalExpressionSyntax => "conditional expression",
                BinaryExpressionSyntax binary when binary.IsKind(SyntaxKind.LogicalAndExpression) || binary.IsKind(SyntaxKind.LogicalOrExpression) => "short-circuit expression",
                _ => null
            };

            if (kind is not null)
            {
                return kind;
            }
        }

        return null;
    }
}
