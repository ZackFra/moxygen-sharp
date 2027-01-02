using System.Diagnostics;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using MoxygenSharp.Moxygen;
using MoxygenSharp.Transpiler;

if (args.Length == 0 || args[0] is "-h" or "--help")
{
    Console.WriteLine("moxygen-sharp transpile <apexDir> <csharpDir>");
    Console.WriteLine("moxygen-sharp run <apexDir> --entry Class.method");
    Console.WriteLine("moxygen-sharp test <apexDir>");
    Console.WriteLine("moxygen-sharp probe <dir> [--report out.json] [--timeout seconds] [--strict]");
    Console.WriteLine("moxygen-sharp check <dir> [--report out.json] [--top N] [--strict]");
    Console.WriteLine("moxygen-sharp check-run <dir> [--report out.json] [--timeout seconds] [--top N] [--isolate] [--strict]");
    Console.WriteLine("  --extra-dir <dir> adds a source directory; --only-dir ignores other sfdx package directories");
    return 0;
}

var rest = new List<string>();
var extraDirs = new List<string>();
for (var i = 0; i < args.Length; i++)
{
    if (args[i] == "--extra-dir" && i + 1 < args.Length)
    {
        var extraDir = Path.GetFullPath(args[++i]);
        if (!Directory.Exists(extraDir))
        {
            Console.Error.WriteLine($"Directory not found: {extraDir}");
            return 2;
        }
        extraDirs.Add(extraDir);
    }
    else if (args[i] == "--only-dir") Environment.SetEnvironmentVariable(PackageDirectories.OnlyVariable, "1");
    else rest.Add(args[i]);
}
if (extraDirs.Count > 0) Environment.SetEnvironmentVariable(PackageDirectories.ExtraVariable, string.Join(Path.PathSeparator, extraDirs));
args = rest.ToArray();

if (args[0] == "transpile")
{
    if (args.Length < 3)
    {
        Console.Error.WriteLine("Usage: moxygen-sharp transpile <apexDir> <csharpDir>");
        return 1;
    }

    var results = ApexTranspiler.ConvertDirectory(args[1], args[2], "UserApex", includeTests: true);
    NumericConversionRepair.ApplyToDirectory(args[2], results.Where(r => r.Success).Select(r => r.OutputPath), MoxygenSharp.Cli.Check.References());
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

    return Run(args[1], args[entryIndex + 1], args);
}

if (args[0] == "test")
{
    if (args.Length < 2)
    {
        Console.Error.WriteLine("Usage: moxygen-sharp test <apexDir>");
        return 1;
    }

    return RunTests(args[1], args);
}

if (args[0] == "probe")
{
    return MoxygenSharp.Cli.Probe.Run(args);
}

if (args[0] == "check")
{
    return MoxygenSharp.Cli.Check.Run(args);
}

if (args[0] == "check-run")
{
    return MoxygenSharp.Cli.CheckRun.Run(args);
}

Console.Error.WriteLine($"Unknown command '{args[0]}'");
return 1;

static bool IsMoxygenClasses(string apexDir)
{
    var full = Path.GetFullPath(apexDir).TrimEnd(Path.DirectorySeparatorChar);
    return full.EndsWith(Path.Combine("apex", "moxygen", "classes"), StringComparison.OrdinalIgnoreCase);
}

static string NamespaceFor(string apexDir, string[] args)
{
    var namespaceIndex = Array.IndexOf(args, "--namespace");
    if (namespaceIndex >= 0 && namespaceIndex + 1 < args.Length)
    {
        return args[namespaceIndex + 1];
    }

    return IsMoxygenClasses(apexDir) ? "Moxygen" : "UserApex";
}

static int Run(string apexDir, string entry, string[] args)
{
    var ns = NamespaceFor(apexDir, args);
    var testsOnly = IsMoxygenClasses(apexDir) || args.Contains("--tests-only");
    var work = Path.Combine(Path.GetTempPath(), "moxygen-sharp-" + Guid.NewGuid().ToString("N"));
    var generated = Path.Combine(work, "generated");
    Directory.CreateDirectory(generated);
    var results = ApexTranspiler.ConvertDirectory(apexDir, generated, ns, includeTests: true);
    if (ns != "Moxygen") NumericConversionRepair.ApplyToDirectory(generated, results.Where(r => r.Success).Select(r => r.OutputPath), MoxygenSharp.Cli.Check.References());
    var failed = results.Where(result => !result.Success).ToList();
    if (failed.Count > 0)
    {
        foreach (var failure in failed)
        {
            Console.Error.WriteLine($"FAIL {failure.SourcePath}: {failure.Error}");
        }

        return 2;
    }

    if (testsOnly)
    {
        foreach (var file in Directory.GetFiles(generated, "*.cs"))
        {
            if (!Path.GetFileNameWithoutExtension(file).EndsWith("Test", StringComparison.OrdinalIgnoreCase))
            {
                File.Delete(file);
            }
        }
    }

    var runtimeDll = typeof(Apex.System.SObject).Assembly.Location;
    var moxygenDll = typeof(MoxygenBootstrap).Assembly.Location;
    File.WriteAllText(Path.Combine(work, "UserApex.csproj"), $"""
        <Project Sdk="Microsoft.NET.Sdk">
          <PropertyGroup>
            <OutputType>Exe</OutputType>
            <TargetFramework>net10.0</TargetFramework><LangVersion>13</LangVersion><WarningLevel>0</WarningLevel>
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
            <Reference Include="nunit.framework">
              <HintPath>{typeof(NUnit.Framework.TestAttribute).Assembly.Location}</HintPath>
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

        MoxygenBootstrap.Reset();
        var type = typeof({{ns}}.{{parts[0]}});
        var method = type.GetMethod("{{parts[1]}}", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
        if (method == null)
        {
            Console.Error.WriteLine("Entry method not found: {{entry}}");
            return 1;
        }

        try
        {
            var result = method.Invoke(null, null);
            if (result != null)
            {
                Console.WriteLine(result);
            }
        }
        catch (TargetInvocationException ex)
        {
            Console.Error.WriteLine(ex.InnerException?.Message ?? ex.Message);
            return 1;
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

static int RunTests(string apexDir, string[] args)
{
    var ns = NamespaceFor(apexDir, args);
    var testsOnly = IsMoxygenClasses(apexDir) || args.Contains("--tests-only");
    var runtimeDll = typeof(Apex.System.SObject).Assembly.Location;
    var moxygenDll = typeof(MoxygenBootstrap).Assembly.Location;
    var nunitDll = typeof(NUnit.Framework.TestAttribute).Assembly.Location;
    var work = CacheDirectory("test", apexDir, ns, testsOnly, runtimeDll, moxygenDll, nunitDll);
    var output = Path.Combine(work, "out");
    var dll = Path.Combine(output, "UserApex.dll");
    if (!File.Exists(dll))
    {
        if (Directory.Exists(work))
        {
            Directory.Delete(work, true);
        }

        var generated = Path.Combine(work, "generated");
        Directory.CreateDirectory(generated);
        var results = ApexTranspiler.ConvertDirectory(apexDir, generated, ns, includeTests: true);
        if (ns != "Moxygen") NumericConversionRepair.ApplyToDirectory(generated, results.Where(r => r.Success).Select(r => r.OutputPath), MoxygenSharp.Cli.Check.References());
        var failed = results.Where(result => !result.Success).ToList();
        if (failed.Count > 0)
        {
            foreach (var failure in failed)
            {
                Console.Error.WriteLine($"FAIL {failure.SourcePath}: {failure.Error}");
            }

            Directory.Delete(work, true);
            return 2;
        }

        if (testsOnly)
        {
            foreach (var file in Directory.GetFiles(generated, "*.cs"))
            {
                if (!Path.GetFileNameWithoutExtension(file).EndsWith("Test", StringComparison.OrdinalIgnoreCase))
                {
                    File.Delete(file);
                }
            }
        }

        WriteUserApexProject(work, runtimeDll, moxygenDll, nunitDll);
        File.WriteAllText(Path.Combine(work, "Program.cs"), """
            using System;
            using System.Linq;
            using System.Reflection;
            using Apex.ApexSharp.NUnit;
            using MoxygenSharp.Moxygen;

            var passed = 0;
            var failed = 0;
            foreach (var type in Assembly.GetExecutingAssembly().GetTypes().Where(type => type.GetCustomAttribute<TestFixtureAttribute>() != null).OrderBy(type => type.FullName))
            {
                foreach (var method in type.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly).Where(method => method.GetCustomAttribute<TestAttribute>() != null).OrderBy(method => method.Name))
                {
                    MoxygenBootstrap.Reset();
                    try
                    {
                        object instance = method.IsStatic ? null : Activator.CreateInstance(type, nonPublic: true);
                        foreach (var setup in type.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly).Where(candidate => candidate.GetCustomAttribute<NUnit.Framework.SetUpAttribute>() != null))
                        {
                            object setupInstance = setup.IsStatic ? null : instance ?? Activator.CreateInstance(type, nonPublic: true);
                            setup.Invoke(setupInstance, null);
                        }

                        method.Invoke(instance, null);
                        passed++;
                        Console.WriteLine($"PASS {type.Name}.{method.Name}");
                    }
                    catch (Exception ex)
                    {
                        failed++;
                        var message = ex is TargetInvocationException invocation ? invocation.InnerException?.Message ?? invocation.Message : ex.Message;
                        Console.WriteLine($"FAIL {type.Name}.{method.Name}: {message}");
                    }
                }
            }

            Console.WriteLine($"{passed} passed, {failed} failed");
            return failed == 0 && passed > 0 ? 0 : 1;
            """);

        var build = RunProcess("dotnet", $"build \"{Path.Combine(work, "UserApex.csproj")}\" -o \"{output}\" --nologo", work);
        if (build != 0 || !File.Exists(dll))
        {
            if (Directory.Exists(work))
            {
                Directory.Delete(work, true);
            }

            return build == 0 ? 1 : build;
        }
    }

    return RunProcess("dotnet", $"exec \"{dll}\"", Directory.GetCurrentDirectory());
}

static void WriteUserApexProject(string work, string runtimeDll, string moxygenDll, string nunitDll)
{
    File.WriteAllText(Path.Combine(work, "UserApex.csproj"), $"""
        <Project Sdk="Microsoft.NET.Sdk">
          <PropertyGroup>
            <OutputType>Exe</OutputType>
            <TargetFramework>net10.0</TargetFramework><LangVersion>13</LangVersion><WarningLevel>0</WarningLevel>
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
            <Reference Include="nunit.framework">
              <HintPath>{nunitDll}</HintPath>
            </Reference>
          </ItemGroup>
        </Project>
        """);
}

static string CacheDirectory(string kind, string apexDir, string ns, bool testsOnly, params string[] dlls)
{
    var builder = new StringBuilder();
    builder.Append(kind).Append('\n').Append(ns).Append('\n').Append(testsOnly).Append('\n');
    builder.Append(FileStamp(typeof(ApexTranspiler).Assembly.Location)).Append('\n');
    builder.Append(FileStamp(typeof(Program).Assembly.Location)).Append('\n');
    foreach (var dll in dlls)
    {
        builder.Append(FileStamp(dll)).Append('\n');
    }

    foreach (var file in PackageDirectories.Files(apexDir).OrderBy(path => path, StringComparer.Ordinal))
    {
        builder.Append(Path.GetRelativePath(apexDir, file)).Append('\n').Append(FileStamp(file)).Append('\n');
    }

    var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(builder.ToString()))).ToLowerInvariant();
    return Path.Combine(Path.GetTempPath(), "moxygen-sharp-cli-cache", hash);
}

static string FileStamp(string path)
{
    using var stream = File.OpenRead(path);
    return Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
}

static int RunProcess(string fileName, string arguments, string workingDirectory)
{
    var start = new ProcessStartInfo(fileName, arguments)
    {
        RedirectStandardOutput = true,
        RedirectStandardError = true,
        UseShellExecute = false,
        WorkingDirectory = workingDirectory
    };
    using var process = Process.Start(start);
    var stdout = process.StandardOutput.ReadToEnd();
    var stderr = process.StandardError.ReadToEnd();
    process.WaitForExit();
    if (!string.IsNullOrWhiteSpace(stdout))
    {
        Console.Write(stdout);
    }

    if (process.ExitCode != 0 && !string.IsNullOrWhiteSpace(stderr))
    {
        Console.Error.Write(stderr);
    }

    return process.ExitCode;
}
