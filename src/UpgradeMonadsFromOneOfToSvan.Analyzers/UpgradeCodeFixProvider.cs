using System;
using System.Collections.Immutable;
using System.Composition;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Editing;

namespace UpgradeMonadsFromOneOfToSvan.Analyzers;

[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(UpgradeCodeFixProvider)), Shared]
public sealed class UpgradeCodeFixProvider : CodeFixProvider
{
    public override ImmutableArray<string> FixableDiagnosticIds =>
        ImmutableArray.Create("UMSV001", "UMSV002", "UMSV003", "UMSV004");

    public override FixAllProvider GetFixAllProvider() => WellKnownFixAllProviders.BatchFixer;

    public override async Task RegisterCodeFixesAsync(CodeFixContext context)
    {
        var doc = context.Document;
        var root = await doc.GetSyntaxRootAsync(context.CancellationToken).ConfigureAwait(false);
        if (root is null) return;

        foreach (var diagnostic in context.Diagnostics)
        {
            switch (diagnostic.Id)
            {
                case "UMSV001":
                    context.RegisterCodeFix(
                        CodeAction.Create(
                            title: "Replace using OneOf.Monads with using Svan.Monads",
                            createChangedDocument: ct => ReplaceUsingAsync(doc, root, diagnostic, ct),
                            equivalenceKey: "ReplaceUsing"),
                        diagnostic);
                    break;

                case "UMSV002":
                    // Option 1: Add compat extensions (minimal code changes)
                    context.RegisterCodeFix(
                        CodeAction.Create(
                            title: "Add OneOf.Monads compatibility extensions (Match/Switch wrappers)",
                            createChangedSolution: ct => AddCompatFileAsync(context.Document.Project.Solution, context.Document.Project.Id, ct),
                            equivalenceKey: "AddCompat"),
                        diagnostic);
                    // Option 2: Swap to native Fold/Do API
                    context.RegisterCodeFix(
                        CodeAction.Create(
                            title: "Replace Match/Switch with native Fold/Do API",
                            createChangedDocument: ct => SwapToNativeApiAsync(doc, root, diagnostic, ct),
                            equivalenceKey: "SwapToNative"),
                        diagnostic);
                    break;

                case "UMSV003":
                    context.RegisterCodeFix(
                        CodeAction.Create(
                            title: "Replace wrapper construction with Svan.Monads factory method",
                            createChangedDocument: ct => ReplaceWrapperConstructionAsync(doc, root, diagnostic, ct),
                            equivalenceKey: "ReplaceWrapperCtor"),
                        diagnostic);
                    break;

                case "UMSV004":
                    context.RegisterCodeFix(
                        CodeAction.Create(
                            title: "Replace implicit conversion with explicit Svan.Monads factory method",
                            createChangedDocument: ct => ReplaceImplicitConversionAsync(doc, root, diagnostic, ct),
                            equivalenceKey: "ReplaceImplicit"),
                        diagnostic);
                    break;
            }
        }
    }

    // ── UMSV001: Replace using ──────────────────────────────────────────

    private static Task<Document> ReplaceUsingAsync(Document doc, SyntaxNode root, Diagnostic diagnostic, CancellationToken ct)
    {
        var node = root.FindNode(diagnostic.Location.SourceSpan);
        var usingDirective = node.FirstAncestorOrSelf<UsingDirectiveSyntax>();
        if (usingDirective is null)
            return Task.FromResult(doc);

        var newUsing = usingDirective.WithName(SyntaxFactory.ParseName("Svan.Monads"))
            .WithTrailingTrivia(usingDirective.GetTrailingTrivia())
            .WithLeadingTrivia(usingDirective.GetLeadingTrivia());

        var newRoot = root.ReplaceNode(usingDirective, newUsing);
        return Task.FromResult(doc.WithSyntaxRoot(newRoot));
    }

    // ── UMSV002 Option A: Add compat file ───────────────────────────────

    private static Task<Solution> AddCompatFileAsync(Solution solution, ProjectId projectId, CancellationToken ct)
    {
        var project = solution.GetProject(projectId);
        if (project is null) return Task.FromResult(solution);

        const string fileName = "OneOfMonadsCompatExtensions.g.cs";
        if (project.Documents.Any(d => string.Equals(d.Name, fileName, StringComparison.OrdinalIgnoreCase)))
            return Task.FromResult(solution);

        var newDocId = DocumentId.CreateNewId(projectId);
        solution = solution.AddDocument(newDocId, fileName, CompatFileSource);
        return Task.FromResult(solution);
    }

    // ── UMSV002 Option B: Swap Match/Switch → Fold/Do ───────────────────

    private static async Task<Document> SwapToNativeApiAsync(Document doc, SyntaxNode root, Diagnostic diagnostic, CancellationToken ct)
    {
        var node = root.FindNode(diagnostic.Location.SourceSpan);
        var identNode = node.FirstAncestorOrSelf<SimpleNameSyntax>();
        if (identNode is null) return doc;

        var ma = identNode.Parent as MemberAccessExpressionSyntax;
        if (ma is null) return doc;

        var inv = ma.Parent as InvocationExpressionSyntax;
        if (inv is null) return doc;

        var model = await doc.GetSemanticModelAsync(ct).ConfigureAwait(false);
        if (model is null) return doc;

        var methodName = identNode.Identifier.ValueText;
        var symbol = model.GetSymbolInfo(ma, ct).Symbol as IMethodSymbol;
        if (symbol is null) return doc;

        var containingType = symbol.ContainingType;
        if (containingType is null) return doc;
        var typeName = containingType.Name;

        var editor = await DocumentEditor.CreateAsync(doc, ct).ConfigureAwait(false);

        if (methodName == "Match")
        {
            // Match(handler1, handler2) → Fold(handler1', handler2')
            // For Option: Match(none => ..., some => some.Value...) → Fold(() => ..., value => value...)
            // For Result: Match(err => err.Value..., suc => suc.Value...) → Fold(e => e..., s => s...)
            // For Either: Match(left, right) → Fold(left, right) (already unwrapped in OneOf)
            var args = inv.ArgumentList.Arguments;
            if (args.Count != 2) return doc;

            var arg0 = RewriteMatchLambda(args[0].Expression, typeName, isFirstArg: true);
            var arg1 = RewriteMatchLambda(args[1].Expression, typeName, isFirstArg: false);

            var newInv = inv.WithExpression(
                    ma.WithName(SyntaxFactory.IdentifierName("Fold")))
                .WithArgumentList(SyntaxFactory.ArgumentList(
                    SyntaxFactory.SeparatedList(new[]
                    {
                        SyntaxFactory.Argument(arg0),
                        SyntaxFactory.Argument(arg1)
                    })));

            editor.ReplaceNode(inv, newInv.WithTriviaFrom(inv));
        }
        else if (methodName == "Switch")
        {
            // Switch(handler1, handler2) → .Do(handler2').DoIfNone/DoIfError/DoIfLeft(handler1')
            var args = inv.ArgumentList.Arguments;
            if (args.Count != 2) return doc;

            var errorAction = RewriteMatchLambda(args[0].Expression, typeName, isFirstArg: true);
            var successAction = RewriteMatchLambda(args[1].Expression, typeName, isFirstArg: false);

            var doIfMethod = typeName switch
            {
                "Option" => "DoIfNone",
                "Result" => "DoIfError",
                "Try" => "DoIfError",
                "Either" => "DoIfLeft",
                _ => "DoIfError"
            };

            // receiver.Do(successAction).DoIfXxx(errorAction)
            var receiver = ma.Expression;
            var doCall = SyntaxFactory.InvocationExpression(
                SyntaxFactory.MemberAccessExpression(
                    SyntaxKind.SimpleMemberAccessExpression,
                    receiver,
                    SyntaxFactory.IdentifierName("Do")),
                SyntaxFactory.ArgumentList(
                    SyntaxFactory.SingletonSeparatedList(
                        SyntaxFactory.Argument(successAction))));

            // For Option.DoIfNone, the lambda takes no parameters: () => ...
            var errorArg = typeName == "Option"
                ? WrapAsParameterlessAction(errorAction)
                : errorAction;

            var doIfCall = SyntaxFactory.InvocationExpression(
                SyntaxFactory.MemberAccessExpression(
                    SyntaxKind.SimpleMemberAccessExpression,
                    doCall,
                    SyntaxFactory.IdentifierName(doIfMethod)),
                SyntaxFactory.ArgumentList(
                    SyntaxFactory.SingletonSeparatedList(
                        SyntaxFactory.Argument(errorArg))));

            editor.ReplaceNode(inv, doIfCall.WithTriviaFrom(inv));
        }

        return editor.GetChangedDocument();
    }

    /// <summary>
    /// Rewrites a Match/Switch lambda to strip wrapper type parameters.
    /// For Option None arg: (none) => ... → () => ...  (drops parameter)
    /// For Option Some arg: (some) => some.Value... → (value) => value...
    /// For Result/Try/Either: (wrapper) => wrapper.Value... → (x) => x...
    /// </summary>
    private static ExpressionSyntax RewriteMatchLambda(ExpressionSyntax lambda, string monadType, bool isFirstArg)
    {
        // For Option's None parameter (first arg): strip parameter entirely → () => body
        if (monadType == "Option" && isFirstArg)
        {
            if (lambda is SimpleLambdaExpressionSyntax simpleLambda)
            {
                // (none) => expr → () => expr (but replace references to none with nothing - they shouldn't exist)
                return SyntaxFactory.ParenthesizedLambdaExpression(
                    SyntaxFactory.ParameterList(),
                    simpleLambda.Body)
                    .WithArrowToken(simpleLambda.ArrowToken)
                    .NormalizeWhitespace();
            }
            if (lambda is ParenthesizedLambdaExpressionSyntax parenLambda)
            {
                return parenLambda.WithParameterList(SyntaxFactory.ParameterList())
                    .NormalizeWhitespace();
            }
            return lambda;
        }

        // For all other cases: strip .Value access from the wrapper parameter
        if (lambda is SimpleLambdaExpressionSyntax simple)
        {
            var paramName = simple.Parameter.Identifier.ValueText;
            var newBody = StripValueAccess(simple.Body, paramName);
            return simple.WithBody(newBody);
        }
        if (lambda is ParenthesizedLambdaExpressionSyntax paren && paren.ParameterList.Parameters.Count == 1)
        {
            var paramName = paren.ParameterList.Parameters[0].Identifier.ValueText;
            var newBody = StripValueAccess(paren.Body, paramName);
            return paren.WithBody(newBody);
        }

        return lambda;
    }

    /// <summary>
    /// Replaces all occurrences of `paramName.Value` with just `paramName` in the syntax tree.
    /// </summary>
    private static CSharpSyntaxNode StripValueAccess(CSharpSyntaxNode body, string paramName)
    {
        return body.ReplaceNodes(
            body.DescendantNodes().OfType<MemberAccessExpressionSyntax>()
                .Where(m => m.Name.Identifier.ValueText == "Value"
                         && m.Expression is IdentifierNameSyntax id
                         && id.Identifier.ValueText == paramName),
            (original, _) => ((MemberAccessExpressionSyntax)original).Expression.WithTriviaFrom(original));
    }

    /// <summary>
    /// Wraps a lambda like `(none) => action(none)` into `() => action(new None())` for Option.DoIfNone.
    /// Since the None parameter is typically unused, we simplify to just `() => body`.
    /// </summary>
    private static ExpressionSyntax WrapAsParameterlessAction(ExpressionSyntax lambda)
    {
        if (lambda is SimpleLambdaExpressionSyntax simple)
        {
            return SyntaxFactory.ParenthesizedLambdaExpression(
                SyntaxFactory.ParameterList(),
                simple.Body)
                .WithArrowToken(simple.ArrowToken)
                .NormalizeWhitespace();
        }
        if (lambda is ParenthesizedLambdaExpressionSyntax paren)
        {
            return paren.WithParameterList(SyntaxFactory.ParameterList())
                .NormalizeWhitespace();
        }
        return lambda;
    }

    // ── UMSV003: Replace wrapper construction ───────────────────────────

    private static async Task<Document> ReplaceWrapperConstructionAsync(Document doc, SyntaxNode root, Diagnostic diagnostic, CancellationToken ct)
    {
        var node = root.FindNode(diagnostic.Location.SourceSpan);
        var obj = node.FirstAncestorOrSelf<ObjectCreationExpressionSyntax>();
        if (obj is null)
            return doc;

        var model = await doc.GetSemanticModelAsync(ct).ConfigureAwait(false);
        if (model is null) return doc;

        var type = model.GetTypeInfo(obj, ct).Type as INamedTypeSymbol;
        if (type is null) return doc;

        var editor = await DocumentEditor.CreateAsync(doc, ct).ConfigureAwait(false);

        var converted = model.GetTypeInfo(obj, ct).ConvertedType as INamedTypeSymbol;

        ExpressionSyntax replacement = obj;
        var firstArg = obj.ArgumentList?.Arguments.FirstOrDefault()?.ToString() ?? "";

        if (type.Name == "Some")
        {
            var tArg = type.TypeArguments.Length == 1 ? type.TypeArguments[0] : null;
            if (tArg is null)
                replacement = SyntaxFactory.ParseExpression("Option.Some(" + firstArg + ")");
            else
                replacement = SyntaxFactory.ParseExpression($"Option<{tArg.ToDisplayString()}>.Some({firstArg})");
        }
        else if (type.Name == "Success" && converted is { Name: "Result", TypeArguments.Length: 2 })
        {
            var tError = converted.TypeArguments[0].ToDisplayString();
            var tSuccess = converted.TypeArguments[1].ToDisplayString();
            replacement = SyntaxFactory.ParseExpression($"Result<{tError}, {tSuccess}>.Success({firstArg})");
        }
        else if (type.Name == "Success" && converted is { Name: "Try", TypeArguments.Length: 1 })
        {
            var tSuccess = converted.TypeArguments[0].ToDisplayString();
            replacement = SyntaxFactory.ParseExpression($"Try<{tSuccess}>.Success({firstArg})");
        }
        else if (type.Name == "Error" && converted is { Name: "Result", TypeArguments.Length: 2 })
        {
            var tError = converted.TypeArguments[0].ToDisplayString();
            var tSuccess = converted.TypeArguments[1].ToDisplayString();
            replacement = SyntaxFactory.ParseExpression($"Result<{tError}, {tSuccess}>.Error({firstArg})");
        }
        else if (type.Name == "None" && converted is { Name: "Option", TypeArguments.Length: 1 })
        {
            var t = converted.TypeArguments[0].ToDisplayString();
            replacement = SyntaxFactory.ParseExpression($"Option<{t}>.None()");
        }

        editor.ReplaceNode(obj, replacement.WithTriviaFrom(obj));
        return editor.GetChangedDocument();
    }

    // ── UMSV004: Replace implicit conversion ────────────────────────────

    private static async Task<Document> ReplaceImplicitConversionAsync(Document doc, SyntaxNode root, Diagnostic diagnostic, CancellationToken ct)
    {
        var node = root.FindNode(diagnostic.Location.SourceSpan);

        var model = await doc.GetSemanticModelAsync(ct).ConfigureAwait(false);
        if (model is null) return doc;

        var editor = await DocumentEditor.CreateAsync(doc, ct).ConfigureAwait(false);

        ExpressionSyntax? rhs = null;
        ITypeSymbol? targetType = null;

        if (node is AssignmentExpressionSyntax assign)
        {
            rhs = assign.Right;
            targetType = model.GetTypeInfo(assign.Left, ct).Type;
        }
        else
        {
            var eq = node.FirstAncestorOrSelf<EqualsValueClauseSyntax>();
            if (eq?.Value is null) return doc;
            rhs = eq.Value;

            var parent = eq.Parent;
            targetType = parent switch
            {
                VariableDeclaratorSyntax v when v.Parent is VariableDeclarationSyntax vd => model.GetTypeInfo(vd.Type, ct).Type,
                PropertyDeclarationSyntax p => model.GetTypeInfo(p.Type, ct).Type,
                FieldDeclarationSyntax f => model.GetTypeInfo(f.Declaration.Type, ct).Type,
                _ => null
            };
        }

        if (rhs is null || targetType is not INamedTypeSymbol nt) return doc;

        var rhsType = model.GetTypeInfo(rhs, ct).Type;
        if (rhsType is null) return doc;

        ExpressionSyntax replacement = rhs;

        if (nt.Name == "Result" && nt.TypeArguments.Length == 2)
        {
            var tError = nt.TypeArguments[0].ToDisplayString();
            var tSuccess = nt.TypeArguments[1].ToDisplayString();

            if (SymbolEqualityComparer.Default.Equals(rhsType, nt.TypeArguments[1]))
                replacement = SyntaxFactory.ParseExpression($"Result<{tError}, {tSuccess}>.Success({rhs})");
            else if (SymbolEqualityComparer.Default.Equals(rhsType, nt.TypeArguments[0]))
                replacement = SyntaxFactory.ParseExpression($"Result<{tError}, {tSuccess}>.Error({rhs})");
        }
        else if (nt.Name == "Try" && nt.TypeArguments.Length == 1)
        {
            var tSuccess = nt.TypeArguments[0].ToDisplayString();
            if (SymbolEqualityComparer.Default.Equals(rhsType, nt.TypeArguments[0]))
                replacement = SyntaxFactory.ParseExpression($"Try<{tSuccess}>.Success({rhs})");
            else
                replacement = SyntaxFactory.ParseExpression($"Try<{tSuccess}>.Exception({rhs})");
        }
        else if (nt.Name == "Option" && nt.TypeArguments.Length == 1)
        {
            var t = nt.TypeArguments[0].ToDisplayString();
            if (SymbolEqualityComparer.Default.Equals(rhsType, nt.TypeArguments[0]))
                replacement = SyntaxFactory.ParseExpression($"Option<{t}>.Some({rhs})");
        }
        else if (nt.Name == "Either" && nt.TypeArguments.Length == 2)
        {
            var tLeft = nt.TypeArguments[0].ToDisplayString();
            var tRight = nt.TypeArguments[1].ToDisplayString();

            if (SymbolEqualityComparer.Default.Equals(rhsType, nt.TypeArguments[1]))
                replacement = SyntaxFactory.ParseExpression($"Either<{tLeft}, {tRight}>.FromRight({rhs})");
            else if (SymbolEqualityComparer.Default.Equals(rhsType, nt.TypeArguments[0]))
                replacement = SyntaxFactory.ParseExpression($"Either<{tLeft}, {tRight}>.FromLeft({rhs})");
        }

        if (node is AssignmentExpressionSyntax a)
        {
            editor.ReplaceNode(a.Right, replacement.WithTriviaFrom(a.Right));
        }
        else
        {
            var eq = node.FirstAncestorOrSelf<EqualsValueClauseSyntax>();
            if (eq is null) return doc;
            editor.ReplaceNode(eq.Value, replacement.WithTriviaFrom(eq.Value));
        }

        return editor.GetChangedDocument();
    }

    // ── Compat file source ──────────────────────────────────────────────

    public const string CompatFileSource = @"// <auto-generated/>
#nullable enable

// Compatibility helpers to ease migration from OneOf.Monads to Svan.Monads v2.x.
//
// Provides:
//  1. Wrapper types (Some<T>, Success<T>, Error<T>, None) with implicit operators
//     so existing code constructing wrappers continues to compile.
//  2. Match/Switch extension methods that accept wrapper-typed lambdas, delegating
//     to the native Fold/Do APIs under the hood.
//  3. Convenience extension methods (ToResult, ToTry, ToOption) as lightweight
//     replacements for the removed implicit conversions.

namespace OneOf
{
    /// <summary>Compat type mimicking OneOf.None.</summary>
    public readonly struct None { }
}

namespace OneOf.Monads
{
    /// <summary>Compat wrapper mimicking OneOf.Some&lt;T&gt;.</summary>
    public readonly struct Some<T>
    {
        public Some(T value) => Value = value;
        public T Value { get; }

        public static implicit operator global::Svan.Monads.Option<T>(Some<T> some)
            => global::Svan.Monads.Option<T>.Some(some.Value);
    }

    /// <summary>Compat wrapper mimicking OneOf.Success&lt;T&gt;.</summary>
    public readonly struct Success<T>
    {
        public Success(T value) => Value = value;
        public T Value { get; }
    }

    /// <summary>Compat wrapper mimicking OneOf.Error&lt;T&gt;.</summary>
    public readonly struct Error<T>
    {
        public Error(T value) => Value = value;
        public T Value { get; }
    }

    public static class OneOfMonadsCompatExtensions
    {
        // ── Option<T> ───────────────────────────────────────────────────

        public static TResult Match<T, TResult>(this global::Svan.Monads.Option<T> option,
            System.Func<global::OneOf.None, TResult> none,
            System.Func<Some<T>, TResult> some)
            => option.Fold(
                () => none(new global::OneOf.None()),
                value => some(new Some<T>(value)));

        public static void Switch<T>(this global::Svan.Monads.Option<T> option,
            System.Action<global::OneOf.None> none,
            System.Action<Some<T>> some)
        {
            option
                .Do(value => some(new Some<T>(value)))
                .DoIfNone(() => none(new global::OneOf.None()));
        }

        // ── Result<TError, TSuccess> ────────────────────────────────────

        public static TResult Match<TError, TSuccess, TResult>(this global::Svan.Monads.Result<TError, TSuccess> result,
            System.Func<Error<TError>, TResult> error,
            System.Func<Success<TSuccess>, TResult> success)
            => result.Fold(
                e => error(new Error<TError>(e)),
                s => success(new Success<TSuccess>(s)));

        public static void Switch<TError, TSuccess>(this global::Svan.Monads.Result<TError, TSuccess> result,
            System.Action<Error<TError>> error,
            System.Action<Success<TSuccess>> success)
        {
            result
                .Do(s => success(new Success<TSuccess>(s)))
                .DoIfError(e => error(new Error<TError>(e)));
        }

        // ── Try<TSuccess> ───────────────────────────────────────────────

        public static TResult Match<TSuccess, TResult>(this global::Svan.Monads.Try<TSuccess> tried,
            System.Func<Error<System.Exception>, TResult> error,
            System.Func<Success<TSuccess>, TResult> success)
            => tried.Fold(
                ex => error(new Error<System.Exception>(ex)),
                s => success(new Success<TSuccess>(s)));

        public static void Switch<TSuccess>(this global::Svan.Monads.Try<TSuccess> tried,
            System.Action<Error<System.Exception>> error,
            System.Action<Success<TSuccess>> success)
        {
            tried
                .Do(s => success(new Success<TSuccess>(s)))
                .DoIfError(ex => error(new Error<System.Exception>(ex)));
        }

        // ── Either<TLeft, TRight> ───────────────────────────────────────

        public static TResult Match<TLeft, TRight, TResult>(this global::Svan.Monads.Either<TLeft, TRight> either,
            System.Func<TLeft, TResult> left,
            System.Func<TRight, TResult> right)
            => either.Fold(left, right);

        public static void Switch<TLeft, TRight>(this global::Svan.Monads.Either<TLeft, TRight> either,
            System.Action<TLeft> left,
            System.Action<TRight> right)
        {
            either
                .Do(r => right(r))
                .DoIfLeft(l => left(l));
        }

        // ── Implicit-conversion replacements ────────────────────────────
        // These extension methods serve as lightweight replacements for the
        // implicit conversions that were removed in Svan.Monads v2.x.

        public static global::Svan.Monads.Option<T> ToOption<T>(this T value)
            => global::Svan.Monads.Option<T>.Some(value);

        public static global::Svan.Monads.Result<TError, TSuccess> ToSuccess<TError, TSuccess>(this TSuccess value)
            => global::Svan.Monads.Result<TError, TSuccess>.Success(value);

        public static global::Svan.Monads.Result<TError, TSuccess> ToError<TError, TSuccess>(this TError error)
            => global::Svan.Monads.Result<TError, TSuccess>.Error(error);

        public static global::Svan.Monads.Try<T> ToTry<T>(this T value)
            => global::Svan.Monads.Try<T>.Success(value);

        public static global::Svan.Monads.Try<T> ToTryError<T>(this System.Exception ex)
            => global::Svan.Monads.Try<T>.Exception(ex);

        public static global::Svan.Monads.Either<TLeft, TRight> ToLeft<TLeft, TRight>(this TLeft value)
            => global::Svan.Monads.Either<TLeft, TRight>.FromLeft(value);

        public static global::Svan.Monads.Either<TLeft, TRight> ToRight<TLeft, TRight>(this TRight value)
            => global::Svan.Monads.Either<TLeft, TRight>.FromRight(value);
    }
}
";
}
