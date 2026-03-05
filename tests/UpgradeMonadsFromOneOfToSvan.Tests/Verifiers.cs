using Microsoft.CodeAnalysis.CSharp.Testing;
using Microsoft.CodeAnalysis.Testing;
using UpgradeMonadsFromOneOfToSvan.Analyzers;

namespace UpgradeMonadsFromOneOfToSvan.Tests;

public static class CSharpAnalyzerVerifier
{
    public static CSharpAnalyzerTest<UpgradeAnalyzer, DefaultVerifier> CreateTest(string source)
    {
        var test = new CSharpAnalyzerTest<UpgradeAnalyzer, DefaultVerifier>
        {
            TestCode = source,
            ReferenceAssemblies = ReferenceAssemblies.Net.Net80,
        };
        return test;
    }

    public static CSharpAnalyzerTest<UpgradeAnalyzer, DefaultVerifier> CreateTestWithStubs(string source)
    {
        var test = new CSharpAnalyzerTest<UpgradeAnalyzer, DefaultVerifier>
        {
            TestCode = source,
            ReferenceAssemblies = ReferenceAssemblies.Net.Net80,
        };
        test.TestState.Sources.Add(("Stubs.cs", TestStubs.OneOfMonadsStubs));
        test.CompilerDiagnostics = CompilerDiagnostics.None;
        return test;
    }
}

public static class CSharpCodeFixVerifier
{
    public static CSharpCodeFixTest<UpgradeAnalyzer, UpgradeCodeFixProvider, DefaultVerifier> CreateTest(
        string source, string fixedSource, params DiagnosticResult[] expected)
    {
        var test = new CSharpCodeFixTest<UpgradeAnalyzer, UpgradeCodeFixProvider, DefaultVerifier>
        {
            TestCode = source,
            FixedCode = fixedSource,
            ReferenceAssemblies = ReferenceAssemblies.Net.Net80,
        };
        test.ExpectedDiagnostics.AddRange(expected);
        return test;
    }
}

/// <summary>
/// Stub type definitions that mimic the OneOf.Monads / Svan.Monads surface
/// so that the analyzer can resolve types and fire diagnostics in tests.
/// </summary>
internal static class TestStubs
{
    /// <summary>
    /// Defines OneOf.Monads wrapper types: Some, Success, Error, None
    /// plus monad types with Match/Switch methods.
    /// </summary>
    public const string OneOfMonadsStubs = @"
namespace OneOf
{
    public readonly struct None { }
}

namespace OneOf.Monads
{
    public readonly struct Some<T>
    {
        public Some(T value) => Value = value;
        public T Value { get; }
    }

    public readonly struct Success<T>
    {
        public Success(T value) => Value = value;
        public T Value { get; }
    }

    public readonly struct Error<T>
    {
        public Error(T value) => Value = value;
        public T Value { get; }
    }

    public class Option<T>
    {
        public static Option<T> FromSome(T value) => new Option<T>();
        public static Option<T> FromNone() => new Option<T>();

        public TResult Match<TResult>(System.Func<None, TResult> none, System.Func<Some<T>, TResult> some)
            => default!;
        public void Switch(System.Action<None> none, System.Action<Some<T>> some) { }

        public static implicit operator Option<T>(T value) => new Option<T>();
    }

    public class Result<TError, TSuccess>
    {
        public static Result<TError, TSuccess> FromSuccess(TSuccess value) => new Result<TError, TSuccess>();
        public static Result<TError, TSuccess> FromError(TError error) => new Result<TError, TSuccess>();

        public TResult Match<TResult>(System.Func<Error<TError>, TResult> error, System.Func<Success<TSuccess>, TResult> success)
            => default!;
        public void Switch(System.Action<Error<TError>> error, System.Action<Success<TSuccess>> success) { }

        public static implicit operator Result<TError, TSuccess>(TSuccess value) => new Result<TError, TSuccess>();
        public static implicit operator Result<TError, TSuccess>(TError error) => new Result<TError, TSuccess>();
    }

    public class Try<TSuccess>
    {
        public static Try<TSuccess> FromSuccess(TSuccess value) => new Try<TSuccess>();
        public static Try<TSuccess> FromException(System.Exception ex) => new Try<TSuccess>();

        public TResult Match<TResult>(System.Func<Error<System.Exception>, TResult> error, System.Func<Success<TSuccess>, TResult> success)
            => default!;
        public void Switch(System.Action<Error<System.Exception>> error, System.Action<Success<TSuccess>> success) { }

        public static implicit operator Try<TSuccess>(TSuccess value) => new Try<TSuccess>();
        public static implicit operator Try<TSuccess>(System.Exception ex) => new Try<TSuccess>();
    }

    public class Either<TLeft, TRight>
    {
        public static Either<TLeft, TRight> FromLeft(TLeft value) => new Either<TLeft, TRight>();
        public static Either<TLeft, TRight> FromRight(TRight value) => new Either<TLeft, TRight>();

        public TResult Match<TResult>(System.Func<TLeft, TResult> left, System.Func<TRight, TResult> right)
            => default!;
        public void Switch(System.Action<TLeft> left, System.Action<TRight> right) { }

        public static implicit operator Either<TLeft, TRight>(TLeft value) => new Either<TLeft, TRight>();
        public static implicit operator Either<TLeft, TRight>(TRight value) => new Either<TLeft, TRight>();
    }
}
";
}
