using MoxygenSharp.Transpiler;

if (args.Length < 3)
{
    Console.Error.WriteLine("Usage: MoxygenSharp.Transpiler <apexDir> <csharpDir> <namespace> [--tests]");
    return 1;
}

var includeTests = args.Contains("--tests");
var results = ApexTranspiler.ConvertDirectory(args[0], args[1], args[2], includeTests);
if (args[2] != "Moxygen") NumericConversionRepair.ApplyToDirectory(args[1], results.Where(r => r.Success).Select(r => r.OutputPath));
var failed = results.Where(r => !r.Success).ToList();
Console.WriteLine($"Transpiled {results.Count - failed.Count}/{results.Count} files");
foreach (var failure in failed)
{
    Console.Error.WriteLine($"FAIL {failure.SourcePath}: {failure.Error}");
}

return failed.Count == 0 ? 0 : 2;
