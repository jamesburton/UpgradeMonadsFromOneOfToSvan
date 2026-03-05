#!/usr/bin/env dotnet run
using System.Diagnostics;
using System.Text.RegularExpressions;

if (args.Length == 0)
{
    Console.Error.WriteLine("Usage: dotnet run scripts/release.cs <version>");
    Console.Error.WriteLine("  e.g. dotnet run scripts/release.cs 1.0.0");
    return 1;
}

var version = args[0];
if (!Regex.IsMatch(version, @"^\d+\.\d+\.\d+(-[\w.]+)?$"))
{
    Console.Error.WriteLine($"Invalid semver: {version}");
    return 1;
}

var repoRoot = FindRepoRoot(Environment.CurrentDirectory)
    ?? throw new InvalidOperationException("Could not find UpgradeMonadsFromOneOfToSvan.sln. Run from the repo root.");

// Check for clean working tree
var status = RunCapture("git", "status --porcelain", repoRoot);
if (!string.IsNullOrWhiteSpace(status))
{
    Console.Error.WriteLine("Working tree is not clean. Commit or stash changes first.");
    return 1;
}

// Check for duplicate tag
var tagName = $"v{version}";
var existingTags = RunCapture("git", "tag -l " + tagName, repoRoot);
if (!string.IsNullOrWhiteSpace(existingTags))
{
    Console.Error.WriteLine($"Tag {tagName} already exists.");
    return 1;
}

// Update VersionPrefix in Directory.Build.props
var propsPath = Path.Combine(repoRoot, "Directory.Build.props");
var propsContent = File.ReadAllText(propsPath);
var updated = Regex.Replace(
    propsContent,
    @"<VersionPrefix>[^<]+</VersionPrefix>",
    $"<VersionPrefix>{version}</VersionPrefix>");

if (updated == propsContent)
{
    Console.Error.WriteLine("Could not find <VersionPrefix> in Directory.Build.props");
    return 1;
}
File.WriteAllText(propsPath, updated);

// Commit and tag
Run("git", $"add \"{propsPath}\"", repoRoot);
Run("git", $"commit -m \"chore: bump version to {version}\"", repoRoot);
Run("git", $"tag {tagName}", repoRoot);

Console.WriteLine();
Console.WriteLine($"Created commit and tag {tagName}.");
Console.Write("Push to origin? (y/N) ");
var answer = Console.ReadLine()?.Trim().ToLowerInvariant();
if (answer == "y" || answer == "yes")
{
    Run("git", "push", repoRoot);
    Run("git", "push --tags", repoRoot);
    Console.WriteLine("Pushed. CI release workflow will handle the rest.");
}
else
{
    Console.WriteLine($"Run manually when ready:");
    Console.WriteLine($"  git push && git push --tags");
}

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

static int Run(string fileName, string arguments, string workingDirectory)
{
    var psi = new ProcessStartInfo(fileName, arguments)
    {
        UseShellExecute = false,
        WorkingDirectory = workingDirectory,
    };
    var process = Process.Start(psi)!;
    process.WaitForExit();
    return process.ExitCode;
}

static string RunCapture(string fileName, string arguments, string workingDirectory)
{
    var psi = new ProcessStartInfo(fileName, arguments)
    {
        UseShellExecute = false,
        RedirectStandardOutput = true,
        WorkingDirectory = workingDirectory,
    };
    var process = Process.Start(psi)!;
    var output = process.StandardOutput.ReadToEnd();
    process.WaitForExit();
    return output;
}
