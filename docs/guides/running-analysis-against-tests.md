# Running Analysis Against Unit Tests

Command `sharpdetect run` can launch analysis of a test assembly.
Pass `--test`, and the target process becomes the test runner with your assembly loaded into it.

Two runners are supported:
- `Mtp` — test assemblies that run their own tests: `Microsoft.Testing.Platform`-based projects (e.g. TUnit, or NUnit/MSTest with MTP enabled) and xUnit v3
- `VSTest` — classic `VSTest`-based projects (xUnit/NUnit/MSTest with `Microsoft.NET.Test.Sdk`)

The runner is detected from the test assembly. Assemblies that reference `Microsoft.Testing.Platform` or the console runner of xUnit v3 run with `Mtp`, all others with `VSTest`.
Pass `--runner` to choose the runner yourself.
Without `--test`, a `VSTest` project runs none of its tests, and the analysis still exits with `0`.

## Example: Microsoft.Testing.Platform (TUnit)

```bash
sharpdetect run \
  --target "bin/Debug/net10.0/MyTests.dll" \
  --plugin "FastTrack" \
  --test \
  --filter "/*/*/*/RaceFact"
```

See `src/Samples/SimpleDataRaceTestsMtp` for a complete, runnable project using this form.

## Example: VSTest (xUnit)

```bash
sharpdetect run \
  --target "bin/Debug/net10.0/MyTests.dll" \
  --plugin "FastTrack" \
  --test \
  --filter "FullyQualifiedName~RaceFact"
```

See `src/Samples/SimpleDataRaceTestsVSTest` for a complete, runnable project using this form.

## Filtering Tests

The value of `--filter` is passed to the test runner. Its syntax depends on the runner and the test framework:

| Runner | Test framework | Syntax | Passed as |
| --- | --- | --- | --- |
| `Mtp` | TUnit | [`/*/*/*/<test>`](https://github.com/microsoft/testfx/blob/main/docs/mstest-runner-graphqueryfiltering/graph-query-filtering.md) | `--treenode-filter` |
| `Mtp` | xUnit v3 | [`/*/*/*/<test>`](https://xunit.net/docs/query-filter-language) | `-filter` (default console runner) or `--filter-query` (`UseMicrosoftTestingPlatformRunner`) |
| `Mtp` | NUnit, MSTest | [`FullyQualifiedName~<test>`](https://learn.microsoft.com/dotnet/core/testing/selective-unit-tests) | `--filter` |
| `VSTest` | any | [`FullyQualifiedName~<test>`](https://learn.microsoft.com/dotnet/core/testing/selective-unit-tests) | `--filter` |

If no filter is provided, then all tests from given assembly will be run.

With `Mtp`, the analysis is incomplete ([exit code](running-analysis-against-executables.md#exit-code) `6` or `7`) when no test ran (the filter matched none, or the assembly has none), the runner could not run the tests, or it stopped before running all of them (`--maximum-failed-tests`).
The same applies when fewer tests ran than `--minimum-expected-tests` requires.
`VSTest` and the default console runner of xUnit v3 exit with `0` when no test ran, so the exit code of the analysis stays `0` in that case.
Failed tests or a missed coverage threshold alone do not change the exit code of the analysis.

## Additional Runner Arguments

With `--test`, everything after `--` is passed to the test runner (the MTP test application, or `dotnet test` for VSTest):

```bash
sharpdetect run \
  --target "bin/Debug/net10.0/MyTests.dll" \
  --test \
  -- --report-trx
```
