using System.CommandLine;
using Microsoft.Build.Locator;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.MSBuild;
using UpgradeMonadsFromOneOfToSvan.Analyzers;

// Minimal CLI to apply a subset of the code fixes across a solution.
//
// This tool applies the text-level transforms (replace usings, add compat file).
// For semantic-aware transforms (implicit conversions, wrapper ctors), run
// VS/Rider "Fix All" with the UpgradeMonadsFromOneOfToSvan.Analyzers package.

if (!MSBuildLocator.IsRegistered)
{
    var instance = MSBuildLocator.QueryVisualStudioInstances().OrderByDescending(i => i.Version).FirstOrDefault();
    if (instance is not null)
        MSBuildLocator.RegisterInstance(instance);
    else
        MSBuildLocator.RegisterDefaults();
}

var solutionArg = new Argument<string>("solution", "Path to the .sln file");
var addCompatOpt = new Option<bool>("--add-compat", () => true, "Add OneOfMonadsCompatExtensions.g.cs to each project (default true)");
var replaceUsingsOpt = new Option<bool>("--replace-usings", () => true, "Replace using OneOf.Monads with using Svan.Monads (default true)");

var rootCmd = new RootCommand("Upgrade OneOf.Monads usage to Svan.Monads v2.x")
{
    solutionArg,
    addCompatOpt,
    replaceUsingsOpt,
};

rootCmd.SetHandler(async (string slnPath, bool addCompat, bool replaceUsings) =>
{
    using var workspace = MSBuildWorkspace.Create();
    var solution = await workspace.OpenSolutionAsync(slnPath);

    foreach (var project in solution.Projects)
    {
        if (addCompat)
        {
            if (!project.Documents.Any(d => d.Name.Equals("OneOfMonadsCompatExtensions.g.cs", StringComparison.OrdinalIgnoreCase)))
            {
                var newDocId = DocumentId.CreateNewId(project.Id);
                solution = solution.AddDocument(newDocId, "OneOfMonadsCompatExtensions.g.cs", UpgradeCodeFixProvider.CompatFileSource);
            }
        }

        if (replaceUsings)
        {
            foreach (var doc in project.Documents.Where(d => d.SourceCodeKind == SourceCodeKind.Regular))
            {
                var text = await doc.GetTextAsync();
                var original = text.ToString();
                var updated = original
                    .Replace("using OneOf.Monads;", "using Svan.Monads;")
                    .Replace("using OneOf;", "using Svan.Monads;");
                if (updated != original)
                {
                    solution = solution.WithDocumentText(doc.Id, Microsoft.CodeAnalysis.Text.SourceText.From(updated));
                }
            }
        }
    }

    workspace.TryApplyChanges(solution);

    Console.WriteLine("Done. Recommended next step: run IDE 'Fix all' with UpgradeMonadsFromOneOfToSvan.Analyzers for semantic fixes.");
}, solutionArg, addCompatOpt, replaceUsingsOpt);

return await rootCmd.InvokeAsync(args);
