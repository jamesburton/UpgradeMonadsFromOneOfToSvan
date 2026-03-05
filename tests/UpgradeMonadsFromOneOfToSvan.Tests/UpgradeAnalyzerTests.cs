using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace UpgradeMonadsFromOneOfToSvan.Tests;

public class UMSV001_UsingDirectiveTests
{
    [Fact]
    public async Task DetectsUsingOneOfMonads()
    {
        var source = @"
using OneOf.Monads;

namespace TestApp
{
    class Program { }
}";

        var test = CSharpAnalyzerVerifier.CreateTest(source);
        test.CompilerDiagnostics = CompilerDiagnostics.None;
        test.ExpectedDiagnostics.Add(
            new DiagnosticResult("UMSV001", DiagnosticSeverity.Info)
                .WithSpan(2, 1, 2, 20));
        await test.RunAsync();
    }

    [Fact]
    public async Task DetectsUsingOneOfMonadsSubNamespace()
    {
        var source = @"
using OneOf.Monads.Extensions;

namespace TestApp
{
    class Program { }
}";

        var test = CSharpAnalyzerVerifier.CreateTest(source);
        test.CompilerDiagnostics = CompilerDiagnostics.None;
        test.ExpectedDiagnostics.Add(
            new DiagnosticResult("UMSV001", DiagnosticSeverity.Info)
                .WithSpan(2, 1, 2, 31));
        await test.RunAsync();
    }

    [Fact]
    public async Task NoDiagnosticForSystemUsings()
    {
        var source = @"
using System;
using System.Collections.Generic;

namespace TestApp
{
    class Program { }
}";

        var test = CSharpAnalyzerVerifier.CreateTest(source);
        await test.RunAsync();
    }

    [Fact]
    public async Task NoDiagnosticForUsingOneOfOnly()
    {
        var source = @"
using OneOf;

namespace TestApp
{
    class Program { }
}";

        var test = CSharpAnalyzerVerifier.CreateTest(source);
        test.CompilerDiagnostics = CompilerDiagnostics.None;
        await test.RunAsync();
    }

    [Fact]
    public async Task NoDiagnosticForCleanCode()
    {
        var source = @"
using System;

namespace TestApp
{
    class Program
    {
        void M() { var x = 42; }
    }
}";

        var test = CSharpAnalyzerVerifier.CreateTest(source);
        await test.RunAsync();
    }
}

public class UMSV002_MatchSwitchTests
{
    [Fact]
    public async Task DetectsMatchOnOption()
    {
        // Use fully-qualified names to avoid UMSV001 noise
        var source = TestStubs.OneOfMonadsStubs + @"
namespace TestApp
{
    class Program
    {
        void M()
        {
            var opt = OneOf.Monads.Option<int>.FromSome(42);
            var result = opt.{|#0:Match|}(_ => ""none"", s => s.Value.ToString());
        }
    }
}";

        var test = CSharpAnalyzerVerifier.CreateTest(source);
        test.CompilerDiagnostics = CompilerDiagnostics.None;
        test.ExpectedDiagnostics.Add(
            new DiagnosticResult("UMSV002", DiagnosticSeverity.Warning)
                .WithLocation(0)
                .WithArguments("Option", "Match"));
        await test.RunAsync();
    }

    [Fact]
    public async Task DetectsSwitchOnOption()
    {
        var source = TestStubs.OneOfMonadsStubs + @"
namespace TestApp
{
    class Program
    {
        void M()
        {
            var opt = OneOf.Monads.Option<int>.FromSome(42);
            opt.{|#0:Switch|}(_ => { }, s => System.Console.WriteLine(s.Value));
        }
    }
}";

        var test = CSharpAnalyzerVerifier.CreateTest(source);
        test.CompilerDiagnostics = CompilerDiagnostics.None;
        test.ExpectedDiagnostics.Add(
            new DiagnosticResult("UMSV002", DiagnosticSeverity.Warning)
                .WithLocation(0)
                .WithArguments("Option", "Switch"));
        await test.RunAsync();
    }

    [Fact]
    public async Task DetectsMatchOnResult()
    {
        var source = TestStubs.OneOfMonadsStubs + @"
namespace TestApp
{
    class Program
    {
        void M()
        {
            var res = OneOf.Monads.Result<string, int>.FromSuccess(42);
            var x = res.{|#0:Match|}(e => e.Value, s => s.Value.ToString());
        }
    }
}";

        var test = CSharpAnalyzerVerifier.CreateTest(source);
        test.CompilerDiagnostics = CompilerDiagnostics.None;
        test.ExpectedDiagnostics.Add(
            new DiagnosticResult("UMSV002", DiagnosticSeverity.Warning)
                .WithLocation(0)
                .WithArguments("Result", "Match"));
        await test.RunAsync();
    }

    [Fact]
    public async Task DetectsMatchOnTry()
    {
        var source = TestStubs.OneOfMonadsStubs + @"
namespace TestApp
{
    class Program
    {
        void M()
        {
            var tried = OneOf.Monads.Try<int>.FromSuccess(42);
            var x = tried.{|#0:Match|}(e => e.Value.Message, s => s.Value.ToString());
        }
    }
}";

        var test = CSharpAnalyzerVerifier.CreateTest(source);
        test.CompilerDiagnostics = CompilerDiagnostics.None;
        test.ExpectedDiagnostics.Add(
            new DiagnosticResult("UMSV002", DiagnosticSeverity.Warning)
                .WithLocation(0)
                .WithArguments("Try", "Match"));
        await test.RunAsync();
    }

    [Fact]
    public async Task DetectsMatchOnEither()
    {
        var source = TestStubs.OneOfMonadsStubs + @"
namespace TestApp
{
    class Program
    {
        void M()
        {
            var either = OneOf.Monads.Either<string, int>.FromRight(42);
            var x = either.{|#0:Match|}(l => l, r => r.ToString());
        }
    }
}";

        var test = CSharpAnalyzerVerifier.CreateTest(source);
        test.CompilerDiagnostics = CompilerDiagnostics.None;
        test.ExpectedDiagnostics.Add(
            new DiagnosticResult("UMSV002", DiagnosticSeverity.Warning)
                .WithLocation(0)
                .WithArguments("Either", "Match"));
        await test.RunAsync();
    }

    [Fact]
    public async Task DetectsSwitchOnResult()
    {
        var source = TestStubs.OneOfMonadsStubs + @"
namespace TestApp
{
    class Program
    {
        void M()
        {
            var res = OneOf.Monads.Result<string, int>.FromSuccess(42);
            res.{|#0:Switch|}(e => { }, s => { });
        }
    }
}";

        var test = CSharpAnalyzerVerifier.CreateTest(source);
        test.CompilerDiagnostics = CompilerDiagnostics.None;
        test.ExpectedDiagnostics.Add(
            new DiagnosticResult("UMSV002", DiagnosticSeverity.Warning)
                .WithLocation(0)
                .WithArguments("Result", "Switch"));
        await test.RunAsync();
    }

    [Fact]
    public async Task DetectsSwitchOnTry()
    {
        var source = TestStubs.OneOfMonadsStubs + @"
namespace TestApp
{
    class Program
    {
        void M()
        {
            var tried = OneOf.Monads.Try<int>.FromSuccess(42);
            tried.{|#0:Switch|}(e => { }, s => { });
        }
    }
}";

        var test = CSharpAnalyzerVerifier.CreateTest(source);
        test.CompilerDiagnostics = CompilerDiagnostics.None;
        test.ExpectedDiagnostics.Add(
            new DiagnosticResult("UMSV002", DiagnosticSeverity.Warning)
                .WithLocation(0)
                .WithArguments("Try", "Switch"));
        await test.RunAsync();
    }

    [Fact]
    public async Task DetectsSwitchOnEither()
    {
        var source = TestStubs.OneOfMonadsStubs + @"
namespace TestApp
{
    class Program
    {
        void M()
        {
            var either = OneOf.Monads.Either<string, int>.FromRight(42);
            either.{|#0:Switch|}(l => { }, r => { });
        }
    }
}";

        var test = CSharpAnalyzerVerifier.CreateTest(source);
        test.CompilerDiagnostics = CompilerDiagnostics.None;
        test.ExpectedDiagnostics.Add(
            new DiagnosticResult("UMSV002", DiagnosticSeverity.Warning)
                .WithLocation(0)
                .WithArguments("Either", "Switch"));
        await test.RunAsync();
    }

    [Fact]
    public async Task NoDiagnosticForNonMonadMatch()
    {
        var source = @"
using System;

namespace TestApp
{
    class MyClass
    {
        public string Match(Func<string> a, Func<string> b) => a();
    }

    class Program
    {
        void M()
        {
            var x = new MyClass();
            x.Match(() => ""a"", () => ""b"");
        }
    }
}";

        var test = CSharpAnalyzerVerifier.CreateTest(source);
        await test.RunAsync();
    }
}

public class UMSV003_WrapperConstructionTests
{
    [Fact]
    public async Task DetectsNewSome()
    {
        var source = TestStubs.OneOfMonadsStubs + @"
namespace TestApp
{
    class Program
    {
        void M()
        {
            var s = new {|#0:OneOf.Monads.Some<int>|}(42);
        }
    }
}";

        var test = CSharpAnalyzerVerifier.CreateTest(source);
        test.CompilerDiagnostics = CompilerDiagnostics.None;
        test.ExpectedDiagnostics.Add(
            new DiagnosticResult("UMSV003", DiagnosticSeverity.Warning)
                .WithLocation(0)
                .WithArguments("Some"));
        await test.RunAsync();
    }

    [Fact]
    public async Task DetectsNewSuccess()
    {
        var source = TestStubs.OneOfMonadsStubs + @"
namespace TestApp
{
    class Program
    {
        void M()
        {
            var s = new {|#0:OneOf.Monads.Success<int>|}(42);
        }
    }
}";

        var test = CSharpAnalyzerVerifier.CreateTest(source);
        test.CompilerDiagnostics = CompilerDiagnostics.None;
        test.ExpectedDiagnostics.Add(
            new DiagnosticResult("UMSV003", DiagnosticSeverity.Warning)
                .WithLocation(0)
                .WithArguments("Success"));
        await test.RunAsync();
    }

    [Fact]
    public async Task DetectsNewError()
    {
        var source = TestStubs.OneOfMonadsStubs + @"
namespace TestApp
{
    class Program
    {
        void M()
        {
            var e = new {|#0:OneOf.Monads.Error<string>|}(""fail"");
        }
    }
}";

        var test = CSharpAnalyzerVerifier.CreateTest(source);
        test.CompilerDiagnostics = CompilerDiagnostics.None;
        test.ExpectedDiagnostics.Add(
            new DiagnosticResult("UMSV003", DiagnosticSeverity.Warning)
                .WithLocation(0)
                .WithArguments("Error"));
        await test.RunAsync();
    }

    [Fact]
    public async Task DetectsNewNone()
    {
        var source = TestStubs.OneOfMonadsStubs + @"
namespace TestApp
{
    class Program
    {
        void M()
        {
            var n = new {|#0:OneOf.None|}();
        }
    }
}";

        var test = CSharpAnalyzerVerifier.CreateTest(source);
        test.CompilerDiagnostics = CompilerDiagnostics.None;
        test.ExpectedDiagnostics.Add(
            new DiagnosticResult("UMSV003", DiagnosticSeverity.Warning)
                .WithLocation(0)
                .WithArguments("None"));
        await test.RunAsync();
    }

    [Fact]
    public async Task NoDiagnosticForUnrelatedNew()
    {
        var source = @"
namespace TestApp
{
    class Some<T> { public Some(T v) { } }

    class Program
    {
        void M()
        {
            var s = new Some<int>(42);
        }
    }
}";

        var test = CSharpAnalyzerVerifier.CreateTest(source);
        await test.RunAsync();
    }
}

public class UMSV004_ImplicitConversionTests
{
    [Fact]
    public async Task DetectsImplicitConversionToResult_Success()
    {
        var source = @"
namespace TestApp
{
    class Program
    {
        void M()
        {
            OneOf.Monads.Result<string, int> r = {|#0:42|};
        }
    }
}";
        var test = CSharpAnalyzerVerifier.CreateTestWithStubs(source);
        test.ExpectedDiagnostics.Add(
            new DiagnosticResult("UMSV004", DiagnosticSeverity.Warning)
                .WithLocation(0)
                .WithArguments("OneOf.Monads.Result<string, int>"));
        await test.RunAsync();
    }

    [Fact]
    public async Task DetectsImplicitConversionToResult_Error()
    {
        var source = @"
namespace TestApp
{
    class Program
    {
        void M()
        {
            OneOf.Monads.Result<string, int> r = {|#0:""fail""|};
        }
    }
}";
        var test = CSharpAnalyzerVerifier.CreateTestWithStubs(source);
        test.ExpectedDiagnostics.Add(
            new DiagnosticResult("UMSV004", DiagnosticSeverity.Warning)
                .WithLocation(0)
                .WithArguments("OneOf.Monads.Result<string, int>"));
        await test.RunAsync();
    }

    [Fact]
    public async Task DetectsImplicitConversionToTry_Success()
    {
        var source = @"
namespace TestApp
{
    class Program
    {
        void M()
        {
            OneOf.Monads.Try<int> t = {|#0:42|};
        }
    }
}";
        var test = CSharpAnalyzerVerifier.CreateTestWithStubs(source);
        test.ExpectedDiagnostics.Add(
            new DiagnosticResult("UMSV004", DiagnosticSeverity.Warning)
                .WithLocation(0)
                .WithArguments("OneOf.Monads.Try<int>"));
        await test.RunAsync();
    }

    [Fact]
    public async Task DetectsImplicitConversionToTry_Exception()
    {
        var source = @"
namespace TestApp
{
    class Program
    {
        void M()
        {
            var ex = new System.InvalidOperationException();
            OneOf.Monads.Try<int> t = {|#0:ex|};
        }
    }
}";
        var test = CSharpAnalyzerVerifier.CreateTestWithStubs(source);
        test.ExpectedDiagnostics.Add(
            new DiagnosticResult("UMSV004", DiagnosticSeverity.Warning)
                .WithLocation(0)
                .WithArguments("OneOf.Monads.Try<int>"));
        await test.RunAsync();
    }

    [Fact]
    public async Task DetectsImplicitConversionToOption()
    {
        var source = @"
namespace TestApp
{
    class Program
    {
        void M()
        {
            OneOf.Monads.Option<int> opt = {|#0:42|};
        }
    }
}";
        var test = CSharpAnalyzerVerifier.CreateTestWithStubs(source);
        test.ExpectedDiagnostics.Add(
            new DiagnosticResult("UMSV004", DiagnosticSeverity.Warning)
                .WithLocation(0)
                .WithArguments("OneOf.Monads.Option<int>"));
        await test.RunAsync();
    }

    [Fact]
    public async Task DetectsImplicitConversionToEither_Right()
    {
        var source = @"
namespace TestApp
{
    class Program
    {
        void M()
        {
            OneOf.Monads.Either<string, int> e = {|#0:42|};
        }
    }
}";
        var test = CSharpAnalyzerVerifier.CreateTestWithStubs(source);
        test.ExpectedDiagnostics.Add(
            new DiagnosticResult("UMSV004", DiagnosticSeverity.Warning)
                .WithLocation(0)
                .WithArguments("OneOf.Monads.Either<string, int>"));
        await test.RunAsync();
    }

    [Fact]
    public async Task DetectsImplicitConversionToEither_Left()
    {
        var source = @"
namespace TestApp
{
    class Program
    {
        void M()
        {
            OneOf.Monads.Either<string, int> e = {|#0:""hello""|};
        }
    }
}";
        var test = CSharpAnalyzerVerifier.CreateTestWithStubs(source);
        test.ExpectedDiagnostics.Add(
            new DiagnosticResult("UMSV004", DiagnosticSeverity.Warning)
                .WithLocation(0)
                .WithArguments("OneOf.Monads.Either<string, int>"));
        await test.RunAsync();
    }

    [Fact]
    public async Task DetectsImplicitConversionInAssignment()
    {
        var source = @"
namespace TestApp
{
    class Program
    {
        void M()
        {
            OneOf.Monads.Result<string, int> r = OneOf.Monads.Result<string, int>.FromSuccess(1);
            r = {|#0:99|};
        }
    }
}";
        var test = CSharpAnalyzerVerifier.CreateTestWithStubs(source);
        test.ExpectedDiagnostics.Add(
            new DiagnosticResult("UMSV004", DiagnosticSeverity.Warning)
                .WithLocation(0)
                .WithArguments("OneOf.Monads.Result<string, int>"));
        await test.RunAsync();
    }

    [Fact]
    public async Task NoDiagnosticForNormalAssignment()
    {
        var source = @"
namespace TestApp
{
    class Program
    {
        void M()
        {
            int x = 42;
            string s = ""hello"";
        }
    }
}";
        var test = CSharpAnalyzerVerifier.CreateTest(source);
        await test.RunAsync();
    }

    [Fact]
    public async Task NoDiagnosticForVarDeclaration()
    {
        var source = @"
namespace TestApp
{
    class Program
    {
        void M()
        {
            var x = 42;
        }
    }
}";
        var test = CSharpAnalyzerVerifier.CreateTest(source);
        await test.RunAsync();
    }
}
