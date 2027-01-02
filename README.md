# moxygen-sharp

Local Apex development environment that combines [Salesforce Moxygen](https://github.com/ZackFra/Salesforce-Moxygen) with [ApexSharp](https://github.com/apexsharp/apexparser).

User Apex and Moxygen's Apex sources are transpiled to C#. SOQL and DML run against Moxygen's in-memory database, so a Salesforce org is not required.

## How it works

1. ApexSharp's Apex parser and Apex-to-C# transpiler are upgraded to .NET 10 and vendored under `third_party/apexparser`.
2. Moxygen's Apex classes are transpiled into C# and compiled against a local Apex runtime.
3. At startup, `MoxygenBootstrap` puts Moxygen in unit-test mode and registers that mock database as the local `Database` implementation.
4. Your Apex is transpiled with the same ApexSharp pipeline. `insert`, `update`, `delete`, and `[SELECT ...]` calls execute against the in-memory store.
5. `.trigger` files run on DML, custom objects are generated from metadata or Apex usage, and tests can use HTTP mocks, queueable, batch, future, and scheduled jobs, email capture, savepoints, SOSL, aggregate queries, price books, opportunity lines, orders, notes, custom settings, custom metadata, labels, custom permissions, record types, record-type picklist values, `@TestSetup`, and platform events.

## Requirements

- .NET SDK 10

## Build and test

```bash
dotnet test third_party/apexparser/ApexSharp.ApexParser.Tests/ApexSharp.ApexParser.Tests.csproj
dotnet test tests/MoxygenSharp.Tests/MoxygenSharp.Tests.csproj
dotnet test tests/MoxygenSharp.Moxygen.Tests/MoxygenSharp.Moxygen.Tests.csproj
dotnet test tests/ApexSharp.Conformance.Tests/ApexSharp.Conformance.Tests.csproj
dotnet test tests/MoxygenSharp.Coverage.Tests/MoxygenSharp.Coverage.Tests.csproj
```

GitHub Actions runs those tests, the sample Apex commands, and the local Apex test runner on pull requests. `scripts/check.sh coverage` runs the coverage NUnit, coverage CLI, and Moxygen suites. `scripts/check.sh full` runs the full local suite.

The Moxygen project transpiles `apex/moxygen/classes` before compiling. `tests/MoxygenSharp.Moxygen.Tests` transpiles the Moxygen test classes and runs them with NUnit. `apex/apexsharp/classes` holds 100 Apex tests, and the classes they call, that check ApexSharp behavior against the in-memory database.

## Run sample Apex

```bash
dotnet run --project src/MoxygenSharp.Cli -- run samples/hello/classes --entry AccountService.createAcme
```

Each `run` starts a fresh in-memory database.

## CLI

```bash
dotnet run --project src/MoxygenSharp.Cli -- transpile samples/hello/classes out/csharp
dotnet run --project src/MoxygenSharp.Cli -- run samples/hello/classes --entry AccountService.countAccounts
dotnet run --project src/MoxygenSharp.Cli -- test samples/hello/classes
dotnet run --project src/MoxygenSharp.Cli -- test apex/apexsharp/classes
dotnet run --project src/MoxygenSharp.Cli -- test apex/coverage
```

`test` discovers `@IsTest` classes and methods, including private test classes and private test methods, and resets the in-memory database before each method.

`check <dir> [--report out.json] [--top N] [--strict]` transpiles a whole project and reports all compile errors, grouped by normalized message with counts and an example. Code with C# syntax errors is cut out so the remaining errors still surface. Apex line numbers in the output are estimates. The command exits 0 unless `--strict` is given.

The default user runs in GMT. Set `MOXYGEN_TIMEZONE` to an IANA zone such as `America/Los_Angeles` to change it. `Date.today()`, local `Datetime` methods, SOQL date literals, formula `TODAY()` and `UserInfo.getTimeZone()` all follow that zone.

`scripts/corpus.sh [--top N] [--list] [project...]` fetches a pinned set of open-source Apex projects into `~/.cache/moxygen-sharp/corpus` (override with `MOXYGEN_CORPUS_CACHE`) and runs `check` on each.

## Org check

`scripts/org-check.sh [dir]` validates the same probes as `scripts/probe.sh` against a Salesforce org using check-only deploys, then compares the results with a local run. Set `SF_INSTANCE` and `SF_ACCESS_TOKEN`, or `SF_TARGET_ORG` to go through the `sf` CLI. `--dry-run` only builds packages, `--resume` continues an interrupted run, and `--local-report` reuses a `probe.sh` report. See `--help` for all options. Offline tests: `python3 -B -m unittest discover -s tests/org_check`.

## Standard objects

A built-in catalog covers standard Salesforce objects. See [docs/standard-schema.md](docs/standard-schema.md) for per-project schema files and `scripts/export-schema.py`.

## Layout

- `src/MoxygenSharp.Runtime` — Apex runtime used by generated C#
- `src/MoxygenSharp.Transpiler` — ApexSharp wrapper and C# post-processing
- `src/MoxygenSharp.Moxygen` — transpiled Moxygen database and bootstrap
- `src/MoxygenSharp.Cli` — `moxygen-sharp` command
- `apex/moxygen` — vendored Moxygen Apex
- `apex/apexsharp` — Apex classes and 100 tests that verify ApexSharp behavior
- `apex/coverage` — Apex tests for triggers, custom objects, callouts, async jobs, savepoints, metadata, platform events, aggregate queries, and price-book lines
- `docs/coverage-progress.md` — landed coverage slices and remaining gaps
- `samples/hello` — sample local Apex project
- `tests/MoxygenSharp.Moxygen.Tests` — NUnit runner for transpiled Moxygen Apex tests
- `tests/ApexSharp.Conformance.Tests` — NUnit runner for the ApexSharp verification tests
