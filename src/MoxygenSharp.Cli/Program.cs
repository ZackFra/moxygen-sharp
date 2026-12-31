using System.Diagnostics;
using System.Reflection;
using MoxygenSharp.Moxygen;
using MoxygenSharp.Transpiler;

if (args.Length == 0 || args[0] is "-h" or "--help")
{
    Console.WriteLine("moxygen-sharp transpile <apexDir> <csharpDir>");
    Console.WriteLine("moxygen-sharp run <apexDir> --entry Class.method");
    return 0;
}

if (args[0] == "transpile")
{
    if (args.Length < 3)
    {
        Console.Error.WriteLine("Usage: moxygen-sharp transpile <apexDir> <csharpDir>");
        return 1;
    }

    var results = ApexTranspiler.ConvertDirectory(args[1], args[2], "UserApex", includeTests: true);
    var failed = results.Where(result => !result.Success).ToList();
    Console.WriteLine($"Transpiled {results.Count - failed.Count}/{results.Count} files");
    foreach (var failure in failed)
    {
        Console.Error.WriteLine($"FAIL {failure.SourcePath}: {failure.Error}");
    }

    return failed.Count == 0 ? 0 : 2;
}

if (args[0] == "run")
{
    if (args.Length < 2)
    {
        Console.Error.WriteLine("Usage: moxygen-sharp run <apexDir> --entry Class.method");
        return 1;
    }

    var entryIndex = Array.IndexOf(args, "--entry");
    if (entryIndex < 0 || entryIndex + 1 >= args.Length)
    {
        Console.Error.WriteLine("Missing --entry Class.method");
        return 1;
    }

    return Run(args[1], args[entryIndex + 1]);
}

Console.Error.WriteLine($"Unknown command '{args[0]}'");
return 1;

static int Run(string apexDir, string entry)
{
    var work = Path.Combine(Path.GetTempPath(), "moxygen-sharp-" + Guid.NewGuid().ToString("N"));
    var generated = Path.Combine(work, "generated");
    Directory.CreateDirectory(generated);
    var results = ApexTranspiler.ConvertDirectory(apexDir, generated, "UserApex", includeTests: true);
    var failed = results.Where(result => !result.Success).ToList();
    if (failed.Count > 0)
    {
        foreach (var failure in failed)
        {
            Console.Error.WriteLine($"FAIL {failure.SourcePath}: {failure.Error}");
        }

        return 2;
    }

    var runtimeDll = typeof(Apex.System.SObject).Assembly.Location;
    var moxygenDll = typeof(MoxygenBootstrap).Assembly.Location;
    File.WriteAllText(Path.Combine(work, "UserApex.csproj"), $"""
        <Project Sdk="Microsoft.NET.Sdk">
          <PropertyGroup>
            <OutputType>Exe</OutputType>
            <TargetFramework>net8.0</TargetFramework>
            <ImplicitUsings>disable</ImplicitUsings>
            <Nullable>disable</Nullable>
          </PropertyGroup>
          <ItemGroup>
            <Reference Include="MoxygenSharp.Runtime">
              <HintPath>{runtimeDll}</HintPath>
            </Reference>
            <Reference Include="MoxygenSharp.Moxygen">
              <HintPath>{moxygenDll}</HintPath>
            </Reference>
          </ItemGroup>
        </Project>
        """);

    var parts = entry.Split('.');
    if (parts.Length != 2)
    {
        Console.Error.WriteLine("Entry must be Class.method");
        return 1;
    }

    File.WriteAllText(Path.Combine(work, "Program.cs"), $$"""
        using System;
        using System.Reflection;
        using MoxygenSharp.Moxygen;

        MoxygenBootstrap.Initialize();
        var type = typeof(UserApex.{{parts[0]}});
        var method = type.GetMethod("{{parts[1]}}", BindingFlags.Public | BindingFlags.Static);
        if (method == null)
        {
            Console.Error.WriteLine("Entry method not found: {{entry}}");
            return 1;
        }

        var result = method.Invoke(null, null);
        if (result != null)
        {
            Console.WriteLine(result);
        }

        return 0;
        """);

    var start = new ProcessStartInfo("dotnet", $"run --project \"{Path.Combine(work, "UserApex.csproj")}\" --nologo")
    {
        RedirectStandardOutput = true,
        RedirectStandardError = true,
        UseShellExecute = false
    };
    using var process = Process.Start(start);
    var stdout = process.StandardOutput.ReadToEnd();
    var stderr = process.StandardError.ReadToEnd();
    process.WaitForExit();
    if (!string.IsNullOrWhiteSpace(stdout))
    {
        Console.Write(stdout);
    }

    if (process.ExitCode != 0)
    {
        Console.Error.Write(stderr);
    }

    return process.ExitCode;
}
