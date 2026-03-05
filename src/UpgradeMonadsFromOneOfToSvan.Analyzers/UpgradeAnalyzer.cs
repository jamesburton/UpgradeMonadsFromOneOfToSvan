using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace UpgradeMonadsFromOneOfToSvan.Analyzers;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class UpgradeAnalyzer : DiagnosticAnalyzer
{
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        ImmutableArray.Create(
            Diagnostics.UsingOneOfMonads,
            Diagnostics.MatchOrSwitchUsage,
            Diagnostics.WrapperConstruction,
            Diagnostics.ImplicitConversion);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();

        context.RegisterSyntaxNodeAction(AnalyzeUsing, SyntaxKind.UsingDirective);
        context.RegisterSyntaxNodeAction(AnalyzeInvocation, SyntaxKind.InvocationExpression);
        context.RegisterSyntaxNodeAction(AnalyzeObjectCreation, SyntaxKind.ObjectCreationExpression);
        context.RegisterSyntaxNodeAction(AnalyzeAssignment, SyntaxKind.SimpleAssignmentExpression);
        context.RegisterSyntaxNodeAction(AnalyzeEqualsValue, SyntaxKind.EqualsValueClause);
    }

    private static void AnalyzeUsing(SyntaxNodeAnalysisContext ctx)
    {
        var u = (UsingDirectiveSyntax)ctx.Node;
        if (u.Name is null) return;
        var ns = u.Name.ToString();
        if (ns == "OneOf.Monads" || ns.StartsWith("OneOf.Monads.", StringComparison.Ordinal))
        {
            ctx.ReportDiagnostic(Diagnostic.Create(Diagnostics.UsingOneOfMonads, u.GetLocation()));
        }
    }

    private static void AnalyzeInvocation(SyntaxNodeAnalysisContext ctx)
    {
        var inv = (InvocationExpressionSyntax)ctx.Node;
        if (inv.Expression is not MemberAccessExpressionSyntax ma)
            return;

        var name = ma.Name.Identifier.ValueText;
        if (name is not ("Match" or "Switch"))
            return;

        var symbol = ctx.SemanticModel.GetSymbolInfo(ma).Symbol as IMethodSymbol;
        if (symbol is null)
            return;

        // Only warn for monad-like types that come from OneOf.Monads or Svan.Monads.
        var containing = symbol.ContainingType;
        if (containing is null)
            return;

        var typeName = containing.Name;
        var ns = containing.ContainingNamespace?.ToDisplayString() ?? "";
        var isMonad = typeName is "Option" or "Result" or "Try" or "Either";
        var isRelevantNs = ns.EndsWith("Monads", StringComparison.Ordinal) || ns.Contains("Monads", StringComparison.Ordinal);
        if (!isMonad || !isRelevantNs)
            return;

        ctx.ReportDiagnostic(Diagnostic.Create(
            Diagnostics.MatchOrSwitchUsage,
            ma.Name.GetLocation(),
            typeName,
            name));
    }

    private static void AnalyzeObjectCreation(SyntaxNodeAnalysisContext ctx)
    {
        var obj = (ObjectCreationExpressionSyntax)ctx.Node;
        var type = ctx.SemanticModel.GetTypeInfo(obj).Type as INamedTypeSymbol;
        if (type is null)
            return;

        // Wrapper types removed in Svan.Monads v2.x
        if (type.Name is "Some" or "Success" or "Error")
        {
            var ns = type.ContainingNamespace?.ToDisplayString() ?? "";
            if (ns.StartsWith("OneOf", StringComparison.Ordinal) || ns.Contains("OneOf", StringComparison.Ordinal) || ns.Contains("Monads", StringComparison.Ordinal))
            {
                ctx.ReportDiagnostic(Diagnostic.Create(Diagnostics.WrapperConstruction, obj.Type.GetLocation(), type.Name));
            }
        }

        // None is in OneOf core; some code may still new it.
        if (type.Name is "None")
        {
            var ns = type.ContainingNamespace?.ToDisplayString() ?? "";
            if (ns.StartsWith("OneOf", StringComparison.Ordinal))
            {
                ctx.ReportDiagnostic(Diagnostic.Create(Diagnostics.WrapperConstruction, obj.Type.GetLocation(), type.Name));
            }
        }
    }

    private static void AnalyzeEqualsValue(SyntaxNodeAnalysisContext ctx)
    {
        // Handles `var x = 42;` where x is Result/Try, as well as field initializers.
        var eq = (EqualsValueClauseSyntax)ctx.Node;
        if (eq.Value is null) return;

        var parent = eq.Parent;
        ITypeSymbol? targetType = parent switch
        {
            VariableDeclaratorSyntax v when v.Parent is VariableDeclarationSyntax vd => ctx.SemanticModel.GetTypeInfo(vd.Type).Type,
            PropertyDeclarationSyntax p => ctx.SemanticModel.GetTypeInfo(p.Type).Type,
            FieldDeclarationSyntax f => ctx.SemanticModel.GetTypeInfo(f.Declaration.Type).Type,
            _ => null
        };

        if (targetType is null)
            return;

        ReportImplicitIfRelevant(ctx, eq.Value, targetType, eq.Value.GetLocation());
    }

    private static void AnalyzeAssignment(SyntaxNodeAnalysisContext ctx)
    {
        var assignment = (AssignmentExpressionSyntax)ctx.Node;
        var leftType = ctx.SemanticModel.GetTypeInfo(assignment.Left).Type;
        if (leftType is null)
            return;

        ReportImplicitIfRelevant(ctx, assignment.Right, leftType, assignment.Right.GetLocation());
    }

    private static void ReportImplicitIfRelevant(SyntaxNodeAnalysisContext ctx, ExpressionSyntax rhs, ITypeSymbol targetType, Location loc)
    {
        if (targetType is not INamedTypeSymbol nt)
            return;

        var rhsType = ctx.SemanticModel.GetTypeInfo(rhs).Type;
        if (rhsType is null)
            return;

        // Result<TError, TSuccess>
        if (nt.Name == "Result" && nt.TypeArguments.Length == 2)
        {
            var tError = nt.TypeArguments[0];
            var tSuccess = nt.TypeArguments[1];

            if (SymbolEqualityComparer.Default.Equals(rhsType, tError) || SymbolEqualityComparer.Default.Equals(rhsType, tSuccess))
            {
                ctx.ReportDiagnostic(Diagnostic.Create(Diagnostics.ImplicitConversion, loc, nt.ToDisplayString()));
            }
        }

        // Try<TSuccess>
        if (nt.Name == "Try" && nt.TypeArguments.Length == 1)
        {
            var tSuccess = nt.TypeArguments[0];
            if (SymbolEqualityComparer.Default.Equals(rhsType, tSuccess) || rhsType.Name.EndsWith("Exception", StringComparison.Ordinal))
            {
                ctx.ReportDiagnostic(Diagnostic.Create(Diagnostics.ImplicitConversion, loc, nt.ToDisplayString()));
            }
        }

        // Option<T>
        if (nt.Name == "Option" && nt.TypeArguments.Length == 1)
        {
            if (SymbolEqualityComparer.Default.Equals(rhsType, nt.TypeArguments[0]))
            {
                ctx.ReportDiagnostic(Diagnostic.Create(Diagnostics.ImplicitConversion, loc, nt.ToDisplayString()));
            }
        }

        // Either<TLeft, TRight>
        if (nt.Name == "Either" && nt.TypeArguments.Length == 2)
        {
            if (SymbolEqualityComparer.Default.Equals(rhsType, nt.TypeArguments[0]) || SymbolEqualityComparer.Default.Equals(rhsType, nt.TypeArguments[1]))
            {
                ctx.ReportDiagnostic(Diagnostic.Create(Diagnostics.ImplicitConversion, loc, nt.ToDisplayString()));
            }
        }
    }
}
