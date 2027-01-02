#!/usr/bin/env bash
set -euo pipefail

root="$(cd "$(dirname "$0")/.." && pwd)"
cd "$root"

export PATH="$HOME/.dotnet:$PATH"
export MSBUILDDISABLENODEREUSE=1

mode="${1:-coverage}"

run_coverage() {
  dotnet test tests/MoxygenSharp.Coverage.Tests/MoxygenSharp.Coverage.Tests.csproj --nologo
  dotnet run --project src/MoxygenSharp.Cli -- test apex/coverage
  dotnet test tests/MoxygenSharp.Moxygen.Tests/MoxygenSharp.Moxygen.Tests.csproj --nologo
}

run_full() {
  dotnet test third_party/apexparser/ApexSharp.ApexParser.Tests/ApexSharp.ApexParser.Tests.csproj --nologo
  dotnet test tests/MoxygenSharp.Tests/MoxygenSharp.Tests.csproj --nologo
  dotnet test tests/ApexSharp.Conformance.Tests/ApexSharp.Conformance.Tests.csproj --nologo
  run_coverage
  output="$(dotnet run --project src/MoxygenSharp.Cli -- run samples/hello/classes --entry AccountService.createAcme | tail -n 1)"
  test "$output" = "Acme"
  count="$(dotnet run --project src/MoxygenSharp.Cli -- run samples/hello/classes --entry AccountService.countAccounts | tail -n 1)"
  test "$count" = "1"
  dotnet run --project src/MoxygenSharp.Cli -- test samples/hello/classes
  dotnet run --project src/MoxygenSharp.Cli -- test apex/apexsharp/classes
}

case "$mode" in
  coverage) run_coverage ;;
  full) run_full ;;
  lean) # Like coverage without the second, CLI-driven run of the same suite; CI still runs it.
    dotnet test tests/MoxygenSharp.Coverage.Tests/MoxygenSharp.Coverage.Tests.csproj --nologo
    dotnet test tests/MoxygenSharp.Moxygen.Tests/MoxygenSharp.Moxygen.Tests.csproj --nologo
    ;;
  golden) scripts/org-eval.py --replay apex/org-golden/*.jsonl ;;
  *)
    echo "Usage: scripts/check.sh [coverage|lean|full|golden]" >&2
    exit 1
    ;;
esac
