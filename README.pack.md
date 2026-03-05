# UpgradeMonadsFromOneOfToSvan.Analyzers

Roslyn analyzers + code fixes to help migrate projects from **OneOf.Monads** to **Svan.Monads v2.x**.

## What it does

Detects and offers fixes for the breaking changes called out in the Svan.Monads v2.x README:

- `using OneOf.Monads;` -> `using Svan.Monads;`
- Wrapper types removed: `Some<T>`, `Success<T>`, `Error<T>`, `None`
- `Match`/`Switch` replaced by `Fold` / `Do*` APIs
- Implicit conversions for `Result` and `Try` removed

## Code fix options

- **Replace using**: swaps `using OneOf.Monads;` with `using Svan.Monads;`
- **Add compatibility extensions**: injects a `OneOfMonadsCompatExtensions.g.cs` file adding `Match`/`Switch`-style APIs (and wrapper types with `.Value`) so existing lambdas compile with minimal changes.
- **Replace wrapper construction**: e.g. `new Some<int>(42)` -> `Option<int>.Some(42)`
- **Replace implicit conversion**: e.g. `Result<string,int> r = 42;` -> `Result<string,int>.Success(42)`

## Notes

- This package does **not** attempt to fully rewrite every Match/Switch call into Fold/Do patterns; the compatibility extension is intended to minimize edits. You can then incrementally modernize.

