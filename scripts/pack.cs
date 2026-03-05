#!/usr/bin/env dotnet run
using System.Diagnostics;

var version = args.Length > 0 ? args[0] : null;

var repoRoot = FindRepoRoot(Environment.CurrentDirectory)
    ?? throw new InvalidOperationException("Could not find UpgradeMonadsFromOneOfToSvan.sln. Run from the repo root.");

var artifactsDir = Path.Combine(repoRoot, "artifacts");
if (Directory.Exists(artifactsDir))
    Directory.Delete(artifactsDir, recursive: true);
Directory.CreateDirectory(artifactsDir);

var projects = new[]
{
    Path.Combine(repoRoot, "src", "UpgradeMonadsFromOneOfToSvan.Analyzers", "UpgradeMonadsFromOneOfToSvan.Analyzers.csproj"),
    Path.Combine(repoRoot, "src", "UpgradeMonadsFromOneOfToSvan.Cli", "UpgradeMonadsFromOneOfToSvan.Cli.csproj"),
};

foreach (var project in projects)
{
    Console.WriteLine($"Packing {Path.GetFileName(project)}...");

    var packArgs = $"pack \"{project}\" -c Release -o \"{artifactsDir}\"";
    if (version is not null)
        packArgs += $" -p:Version={version}";

    var exitCode = Run("dotnet", packArgs);
    if (exitCode != 0)
    {
        Console.Error.WriteLine($"Pack failed for {Path.GetFileName(project)} (exit code {exitCode})");
        return exitCode;
    }
}

Console.WriteLine();
Console.WriteLine("Packages:");
foreach (var pkg in Directory.GetFiles(artifactsDir, "*.nupkg"))
    Console.WriteLine($"  {Path.GetFileName(pkg)}");

return 0;

static string? FindRepoRoot(string startDir)
{
    var dir = startDir;
    while (dir is not null)
    {
        if (File.Exists(Path.Combine(dir, "UpgradeMonadsFromOneOfToSvan.sln")))
            return dir;
        dir = Path.GetDirectoryName(dir);
    }
    return null;
}

static int Run(string fileName, string arguments)
{
    var psi = new ProcessStartInfo(fileName, arguments)
    {
        UseShellExecute = false,
    };
    var process = Process.Start(psi)!;
    process.WaitForExit();
    return process.ExitCode;
}
