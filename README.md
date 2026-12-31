# moxygen-sharp

Local Apex development environment that combines [Salesforce Moxygen](https://github.com/ZackFra/Salesforce-Moxygen) with [ApexSharp](https://github.com/apexsharp/apexparser).

User Apex and Moxygen's Apex sources are transpiled to C#. SOQL and DML run against Moxygen's in-memory database, so a Salesforce org is not required.

## How it works

1. ApexSharp's Apex parser and Apex-to-C# transpiler are upgraded to .NET 8 and vendored under `third_party/apexparser`.
2. Moxygen's Apex classes are transpiled into C# and compiled against a local Apex runtime.
3. At startup, `MoxygenBootstrap` puts Moxygen in unit-test mode and registers that mock database as the local `Database` implementation.
4. Your Apex is transpiled with the same ApexSharp pipeline. `insert`, `update`, `delete`, and `[SELECT ...]` calls execute against the in-memory store.

## Requirements

- .NET SDK 8

## Build and test

```bash
dotnet test third_party/apexparser/ApexSharp.ApexParser.Tests/ApexSharp.ApexParser.Tests.csproj
dotnet test tests/MoxygenSharp.Tests/MoxygenSharp.Tests.csproj
```

GitHub Actions runs those tests, plus the sample Apex commands, on every push and pull request.

The Moxygen project transpiles `apex/moxygen/classes` before compiling.

## Run sample Apex

```bash
dotnet run --project src/MoxygenSharp.Cli -- run samples/hello/classes --entry AccountService.createAcme
```

Each `run` starts a fresh in-memory database.
```

## CLI

```bash
dotnet run --project src/MoxygenSharp.Cli -- transpile samples/hello/classes out/csharp
dotnet run --project src/MoxygenSharp.Cli -- run samples/hello/classes --entry AccountService.countAccounts
```

## Layout

- `src/MoxygenSharp.Runtime` — Apex runtime used by generated C#
- `src/MoxygenSharp.Transpiler` — ApexSharp wrapper and C# post-processing
- `src/MoxygenSharp.Moxygen` — transpiled Moxygen database and bootstrap
- `src/MoxygenSharp.Cli` — `moxygen-sharp` command
- `apex/moxygen` — vendored Moxygen Apex
- `samples/hello` — sample local Apex project
