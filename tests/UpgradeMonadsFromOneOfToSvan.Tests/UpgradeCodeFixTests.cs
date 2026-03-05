using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace UpgradeMonadsFromOneOfToSvan.Tests;

public class UMSV001_CodeFixTests
{
    [Fact]
    public async Task ReplacesUsingOneOfMonadsWithSvanMonads()
    {
        var source = @"
using OneOf.Monads;

namespace TestApp
{
    class Program { }
}";

        var fixedSource = @"
using Svan.Monads;

namespace TestApp
{
    class Program { }
}";

        var expected = new DiagnosticResult("UMSV001", DiagnosticSeverity.Info)
            .WithSpan(2, 1, 2, 20);

        var test = CSharpCodeFixVerifier.CreateTest(source, fixedSource, expected);
        test.CompilerDiagnostics = CompilerDiagnostics.None;
        test.CodeActionEquivalenceKey = "ReplaceUsing";
        await test.RunAsync();
    }

    [Fact]
    public async Task PreservesOtherUsings()
    {
        var source = @"
using System;
using OneOf.Monads;
using System.Collections.Generic;

namespace TestApp
{
    class Program { }
}";

        var fixedSource = @"
using System;
using Svan.Monads;
using System.Collections.Generic;

namespace TestApp
{
    class Program { }
}";

        var expected = new DiagnosticResult("UMSV001", DiagnosticSeverity.Info)
            .WithSpan(3, 1, 3, 20);

        var test = CSharpCodeFixVerifier.CreateTest(source, fixedSource, expected);
        test.CompilerDiagnostics = CompilerDiagnostics.None;
        test.CodeActionEquivalenceKey = "ReplaceUsing";
        await test.RunAsync();
    }
}
