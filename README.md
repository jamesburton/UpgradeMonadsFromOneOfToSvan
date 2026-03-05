# UpgradeMonadsFromOneOfToSvan

A Roslyn analyzer + code fixes to help migrate from **OneOf.Monads** to **Svan.Monads v2.x**.

## Breaking changes addressed

- Monads no longer depend on OneOf; `Match`/`Switch` replaced by `Fold`/`Do*` APIs
- OneOf wrapper types (`Some<T>`, `Success<T>`, `Error<T>`, `None`) removed
- `Result`, `Try`, `Option`, and `Either` no longer have implicit conversions

## Diagnostics

| Rule    | Severity | Description |
|---------|----------|-------------|
| UMSV001 | Info     | `using OneOf.Monads` detected |
| UMSV002 | Warning  | `Match`/`Switch` usage on monad types (`Option`, `Result`, `Try`, `Either`) |
| UMSV003 | Warning  | Wrapper type construction (`new Some<T>(...)`, `new Success<T>(...)`, etc.) |
| UMSV004 | Warning  | Implicit conversion to `Result`, `Try`, `Option`, or `Either` |

## Code fix options

### UMSV001 — Replace using
Swaps `using OneOf.Monads;` with `using Svan.Monads;`.

### UMSV002 — Two options
1. **Add compatibility extensions** — Injects `OneOfMonadsCompatExtensions.g.cs` which:
   - Re-adds `Match`/`Switch` extension methods (delegating to `Fold`/`Do` internally)
   - Provides wrapper structs (`Some<T>`, `Success<T>`, `Error<T>`, `None`) with `.Value` so existing lambdas keep compiling
   - Adds implicit operators from wrapper structs to monads (`Some<T>` -> `Option<T>`, etc.)
   - Adds convenience extensions (`ToOption`, `ToSuccess`, `ToError`, `ToTry`, `ToLeft`, `ToRight`) as replacements for removed implicit conversions

2. **Replace with native Fold/Do API** — Directly rewrites:
   - `Match(none => ..., some => some.Value...)` -> `Fold(() => ..., value => value...)`
   - `Switch(handler1, handler2)` -> `.Do(handler2).DoIfNone/DoIfError/DoIfLeft(handler1)`
   - Strips `.Value` access from wrapper parameters automatically

### UMSV003 — Replace wrapper construction
`new Some<int>(42)` -> `Option<int>.Some(42)`, etc.

### UMSV004 — Replace implicit conversion
`Result<string, int> r = 42;` -> `Result<string, int>.Success(42)`, etc.
Covers `Result`, `Try`, `Option`, and `Either`.

## Projects

- **`src/UpgradeMonadsFromOneOfToSvan.Analyzers`** — Analyzer NuGet package
- **`src/UpgradeMonadsFromOneOfToSvan.Cli`** — CLI tool for bulk using-replacement + compat file injection
- **`tests/UpgradeMonadsFromOneOfToSvan.Tests`** — Unit tests

## Recommended migration path

1. Update package references from `OneOf.Monads` to `Svan.Monads`.
2. Add `UpgradeMonadsFromOneOfToSvan.Analyzers` as an analyzer package.
3. Run **Fix All** for UMSV001 (usings).
4. Run **Fix All** for UMSV002 — choose compat extensions for minimal changes, or native API for a clean migration.
5. Run **Fix All** for UMSV003 (wrapper constructions) and UMSV004 (implicit conversions).
6. Once compiling, gradually refactor from compatibility `Match`/`Switch` to native `Fold`/`Do` if you chose the compat path.

## CLI usage

```bash
dotnet run --project src/UpgradeMonadsFromOneOfToSvan.Cli -- path/to/Solution.sln
```

Options: `--add-compat true|false`, `--replace-usings true|false`.

## Development

### Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download) (pinned via `global.json`)

### Build & test

```bash
dotnet build
dotnet test
```

### Local pack

Pack both NuGet packages into `artifacts/`:

```bash
dotnet run scripts/pack.cs
```

With a custom version:

```bash
dotnet run scripts/pack.cs 0.2.0-beta.1
```

To test the analyzer package locally, add a local NuGet source:

```bash
dotnet nuget add source ./artifacts --name local
```

Then reference the package from a test project:

```xml
<PackageReference Include="UpgradeMonadsFromOneOfToSvan.Analyzers" Version="0.2.0-beta.1" />
```

## Release process

1. Ensure `main` is clean and all tests pass.
2. Run the release script:
   ```bash
   dotnet run scripts/release.cs 1.0.0
   ```
   This updates `VersionPrefix` in `Directory.Build.props`, commits, creates a `v1.0.0` tag, and optionally pushes.
3. Pushing the tag triggers the `release.yml` GitHub Actions workflow, which builds, tests, packs, and publishes to NuGet.org.

### Required setup

Add a `NUGET_API_KEY` secret to your GitHub repository settings (Settings > Secrets and variables > Actions).

## Contributing

1. Fork the repository and create a feature branch.
2. Make your changes and ensure `dotnet test` passes.
3. Open a pull request against `main`.
