using System.Text;
using System.Text.RegularExpressions;
using ApexSharp.ApexToCSharp;

namespace MoxygenSharp.Transpiler;

public sealed class TranspileResult
{
    public string SourcePath { get; init; }
    public string OutputPath { get; init; }
    public bool Success { get; init; }
    public string Error { get; init; }
}

public static class ApexTranspiler
{
    private static readonly Regex ApexSystemQualifierRegex = new(@"(?<!Apex\.)\bSystem\.", RegexOptions.Compiled);
    private static readonly Regex ApexSObjectRegex = new(@"\bsObject\b", RegexOptions.Compiled);
    private static readonly Regex ApexSObjectTypeRegex = new(@"\bsObjectType\b", RegexOptions.Compiled);
    private static readonly Regex ApexSObjectFieldRegex = new(@"\bsObjectField\b", RegexOptions.Compiled);
    private static readonly Regex ApexDateTimeTypeRegex = new(@"\bDateTime\b", RegexOptions.Compiled);
    private static readonly Regex ApexIdTypeRegex = new(@"(?<![\.\w])Id(?![\w])", RegexOptions.Compiled);
    private static readonly Regex UsingSObjectsRegex = new(@"using\s+[\w\.]+\.SObjects;", RegexOptions.Compiled);

    private static readonly HashSet<string> CanonicalTypes = new(StringComparer.OrdinalIgnoreCase);

    public static void RegisterCanonicalTypes(IEnumerable<string> typeNames)
    {
        foreach (var typeName in typeNames)
        {
            CanonicalTypes.Add(typeName);
        }
    }

    public static string ConvertToCSharp(string apexCode, string ns)
    {
        RegisterCanonicalTypes(StandardTypeNames);
        apexCode = MultilineStringSupport.Rewrite(apexCode);
        apexCode = Wide16ACompat.Preprocess(apexCode, ns);
        apexCode = CatalogSchemaSupport.Preprocess(Wide5BCompat.Preprocess(LanguageFormsSupport.RenameSharingMethods(Wide5ACompat.Preprocess(SourceNormalizeSupport.Apply(apexCode, ns), ns), ns), ns));
        apexCode = NameResolutionSupport.Preprocess(ClassStructureSupport.Preprocess(apexCode, ns), ns);
        apexCode = StdlibCompatSupport.Preprocess(CorpusApiSupport.Preprocess(apexCode, ns), ns);
        apexCode = AsyncCompatSupport.Preprocess(apexCode, ns);
        apexCode = FlowSupport.Preprocess(LanguageCompatSupport.Preprocess(ConfigCompatSupport.Preprocess(SecuritySupport.Preprocess(apexCode, ns), ns), ns));
        return ConfigCompatSupport.Postprocess(SecuritySupport.Postprocess(SoqlCompatSupport.Convert(apexCode, ns, prepared => DataCompatSupport.Convert(prepared, ns, code => { apexCode = code;
        apexCode = InlineSoqlSupport.Preprocess(LanguageFormsSupport.Preprocess(apexCode));
        var generated = ClassStructureSupport.Generate(PlatformCompatSupport.Preprocess(apexCode, ns), ns);
        return NameResolutionSupport.Postprocess(FlowSupport.Postprocess(LanguageFormsSupport.Postprocess(InlineSoqlSupport.Postprocess(StdlibCompatSupport.FixInitializers(PostProcess(CatalogSchemaSupport.Postprocess(generated)), ns), ns != "Moxygen"))), ns); }))));
    }

    public static IReadOnlyList<TranspileResult> ConvertDirectory(string apexDir, string csharpDir, string ns, bool includeTests = false)
    {
        Directory.CreateDirectory(csharpDir);
        foreach (var stale in Directory.GetFiles(csharpDir, "*.cs"))
        {
            File.Delete(stale);
        }

        var roots = (ns == "Moxygen" ? SourceRoots(apexDir) : PackageDirectories.Resolve(apexDir).SelectMany(SourceRoots)).ToList();
        var classFiles = roots.SelectMany(root => Directory.GetFiles(root, "*.cls", SearchOption.AllDirectories)).Select(Path.GetFullPath).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(f => f).ToList();
        var triggerFiles = roots.SelectMany(root => Directory.GetFiles(root, "*.trigger", SearchOption.AllDirectories)).Select(Path.GetFullPath).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(f => f).ToList();
        using var legacy = ns == "Moxygen" ? null : LegacyMetadataSupport.Expand(roots);
        if (legacy?.Root != null) roots.Add(legacy.Root);
        SourceNormalizeSupport.Begin(apexDir, classFiles, roots, ns);
        ComponentSupport.Begin(roots, ns);
        var apexSources = classFiles.Concat(triggerFiles).Select(f => Wide5BCompat.Preprocess(LanguageFormsSupport.RenameSharingMethods(Wide5ACompat.Preprocess(SourceNormalizeSupport.Apply(MultilineStringSupport.Rewrite(File.ReadAllText(f)), ns), ns), ns), ns)).ToList();
        CatalogSchemaSupport.Begin(roots, apexSources, ns);
        var customObjects = CustomObjectSupport.Discover(roots, apexSources);
        if (ns != "Moxygen") { CustomObjectSupport.AddShares(customObjects, roots, apexSources); CustomObjectSupport.AddChangeEvents(customObjects, apexSources); CustomObjectSupport.AddHistories(customObjects, apexSources); DataWeaveSupport.Begin(roots, apexSources); NameResolutionSupport.ExtendRuntime(); }
        ClassStructureSupport.Begin(apexSources, ns);
        RegisterCanonicalTypes(StandardTypeNames);
        RegisterCanonicalTypes(classFiles.Select(Path.GetFileNameWithoutExtension));
        RegisterCanonicalTypes(customObjects.Select(item => item.Name));
        NameResolutionSupport.Begin(apexSources.Select(s => ClassStructureSupport.Preprocess(CatalogSchemaSupport.Preprocess(s), ns)).ToList(), customObjects, ns);
        if (ns != "Moxygen") NameResolutionSupport.ExtendProject(customObjects, DataWeaveSupport.Names);
        var results = new List<TranspileResult>();
        Wide7ACompat.Begin();
        foreach (var file in classFiles)
        {
            var name = Path.GetFileNameWithoutExtension(file);
            if (!includeTests && name.EndsWith("Test", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var output = Path.Combine(csharpDir, name + ".cs");
            try
            {
                Wide7ACompat.Enter(file, ns);
                var csharp = ConvertToCSharp(File.ReadAllText(file), ns);
                File.WriteAllText(output, csharp);
                results.Add(new TranspileResult { SourcePath = file, OutputPath = output, Success = true });
            }
            catch (Exception ex)
            {
                results.Add(new TranspileResult
                {
                    SourcePath = file,
                    OutputPath = output,
                    Success = false,
                    Error = ex.Message.Split('\n')[0]
                });
            }
        }

        Wide7ACompat.Leave();
        var triggers = new List<TriggerSource>();
        foreach (var file in triggerFiles)
        {
            var name = Path.GetFileNameWithoutExtension(file);
            var output = Path.Combine(csharpDir, name + ".cs");
            if (File.Exists(output))
            {
                output = Path.Combine(csharpDir, name + "__trigger.cs");
            }

            try
            {
                var rewritten = TriggerSupport.Rewrite(Wide5ACompat.Preprocess(SourceNormalizeSupport.Apply(MultilineStringSupport.Rewrite(File.ReadAllText(file)), ns), ns),
                    ns == "Moxygen" ? null : n => StandardSchema.IsStandard(n) || classFiles.Any(c => Path.GetFileNameWithoutExtension(c).Equals(n, StringComparison.OrdinalIgnoreCase)));
                triggers.Add(rewritten);
                var csharp = ConvertToCSharp(rewritten.ClassSource, ns);
                File.WriteAllText(output, csharp);
                results.Add(new TranspileResult { SourcePath = file, OutputPath = output, Success = true });
            }
            catch (Exception ex)
            {
                results.Add(new TranspileResult
                {
                    SourcePath = file,
                    OutputPath = output,
                    Success = false,
                    Error = ex.Message.Split('\n')[0]
                });
            }
        }

        var projectNamespace = SourceNormalizeSupport.Prefix;
        SourceNormalizeSupport.End();
        WriteOrDelete(Path.Combine(csharpDir, ComponentSupport.FileName), ComponentSupport.Emit(ns));
        FixGeneratedDirectory(csharpDir);
        RewriteGeneratedDoubleLiterals(csharpDir);
        StdlibSupport.Apply(csharpDir, ns);
        AsyncCompatSupport.Apply(csharpDir, ns);
        Wide11CCompat.UsePreciseClock(csharpDir, ns);
        results = results.DistinctBy(result => result.OutputPath).ToList();
        ClassStubSupport.Instrument(results);
        WriteOrDelete(Path.Combine(csharpDir, "MoxygenTriggerRegistration.cs"), triggers.Count > 0 ? TriggerSupport.RegistrationSource(ns, triggers) : null);
        StandardFieldRewriter.RewriteCatalogFields(customObjects, results);
        WriteOrDelete(Path.Combine(csharpDir, CatalogSchemaSupport.FileName), CatalogSchemaSupport.Emit());
        WriteOrDelete(Path.Combine(csharpDir, "MoxygenStandardFields.cs"), CustomObjectSupport.EmitStandardFields(customObjects, results));
        WriteOrDelete(Path.Combine(csharpDir, "MoxygenCustomObjects.cs"), customObjects.Count > 0 || CustomObjectSupport.HasStandardFields ? CustomObjectSupport.Emit(customObjects, roots) : null);
        WriteOrDelete(Path.Combine(csharpDir, "MoxygenPlatform.cs"), ns == "Moxygen" ? null : PlatformCompatSupport.Emit(roots, apexSources));
        var wide23DLabels = MetadataSupport.EmitLabels(roots);
        Wide23DSupport.RecaseLabels(wide23DLabels, results.Where(r => r.Success).Select(r => r.OutputPath));
        WriteOrDelete(Path.Combine(csharpDir, "MoxygenLabels.cs"), wide23DLabels);
        WriteOrDelete(Path.Combine(csharpDir, "MoxygenRecordTypes.cs"), RecordTypeSupport.Emit(RecordTypeSupport.Discover(roots)));
        WriteOrDelete(Path.Combine(csharpDir, "MoxygenValidationRules.cs"), ValidationRuleSupport.Emit(roots));
        WriteOrDelete(Path.Combine(csharpDir, "MoxygenApprovalProcesses.cs"), ApprovalProcessSupport.Emit(roots));
        WriteOrDelete(Path.Combine(csharpDir, "MoxygenSecurity.cs"), SecuritySupport.Emit(roots));
        WriteOrDelete(Path.Combine(csharpDir, "MoxygenFlows.cs"), FlowSupport.Emit(roots, results.Where(r => r.Success).Select(r => r.OutputPath)));
        WriteOrDelete(Path.Combine(csharpDir, "MoxygenCachePartitions.cs"), StdlibCompatSupport.EmitCachePartitions(roots));
        WriteOrDelete(Path.Combine(csharpDir, "MoxygenFieldSets.cs"), CorpusApiSupport.EmitFieldSets(roots));
        WriteOrDelete(Path.Combine(csharpDir, "MoxygenStaticResources.cs"), ns == "Moxygen" ? null : AsyncCompatSupport.EmitResources(roots, apexSources));
        WriteOrDelete(Path.Combine(csharpDir, "MoxygenProfileRecordTypes.cs"), ProfileRecordTypeSupport.Emit(ProfileRecordTypeSupport.Discover(roots)));

        LanguageCompatSupport.Postprocess(results, csharpDir, ns);
        LanguageCompatSupport.PostprocessApi2(results, ns);
        WriteOrDelete(Path.Combine(csharpDir, "MoxygenDataWeave.cs"), ns != "Moxygen" ? DataWeaveSupport.Emit() : null);
        ClassStructureSupport.Postprocess(results, csharpDir, ns);
        if (ns != "Moxygen") StandardFieldRewriter.RewriteRelationships(customObjects, CustomObjectSupport.StandardObjects, results);
        PlatformCompatSupport.Apply(csharpDir, ns);
        NameResolutionSupport.End();
        CovarianceSupport.Postprocess(results, ns);
        RuntimeCompatSupport.Postprocess(results, ns);
        WriteOrDelete(Path.Combine(csharpDir, "MoxygenApexSources.cs"), ns == "Moxygen" ? null : RuntimeCompatSupport.EmitSources(classFiles, apexSources, triggerFiles));
        NullablePrimitiveSupport.Apply(results, ns);
        TypeWideningSupport.Apply(results, ns);
        KeywordMemberSupport.Apply(results, ns);
        CovarianceSupport.MakeEnumsNullable(results, ns);
        ApexSemanticsSupport.Apply(results, ns);
        Wide4ACompat.Apply(results, ns);
        Wide4ECompat.Apply(results, ns);
        Wide5ACompat.Apply(results, ns);
        Wide5BCompat.Apply(results, ns);
        Wide6BCompat.Apply(results, ns);
        Wide7ACompat.Apply(results);
        Wide14MCompat.Apply(results, ns);
        Wide9CCompat.Apply(results, triggers, ns);
        Wide14BCompat.Apply(results, ns);
        WriteOrDelete(Path.Combine(csharpDir, "MoxygenProjectAccess.cs"), ns == "Moxygen" ? null : ProjectAccessSupport.Emit(projectNamespace, apexSources, results));
        CatalogSchemaSupport.Reset();
        return results;
    }

    private static string RewriteFutureMethods(string code)
    {
        var marker = "[Future";
        var searchFrom = 0;
        var suffix = 0;
        while (true)
        {
            var attribute = code.IndexOf(marker, searchFrom, StringComparison.Ordinal);
            if (attribute < 0)
            {
                return code;
            }

            var signature = Regex.Match(code.Substring(attribute), @"public\s+static\s+void\s+(\w+)\s*\(([^)]*)\)\s*\{");
            if (!signature.Success)
            {
                searchFrom = attribute + marker.Length;
                continue;
            }

            var openBrace = attribute + signature.Index + signature.Length - 1;
            var closeBrace = FindMatchingBrace(code, openBrace);
            if (closeBrace < 0)
            {
                return code;
            }

            var name = signature.Groups[1].Value;
            var parameters = signature.Groups[2].Value;
            var body = code.Substring(openBrace, closeBrace - openBrace + 1);
            var args = string.Join(", ", SourceScanner.SplitArgs(parameters, true).Where(parameter => parameter.Length > 0)
                .Select(parameter => Regex.Match(parameter, @"@?\w+$").Value));
            var futureName = name + "_future" + suffix++;
            var className = Regex.Match(code, @"\bclass\s+(\w+)").Groups[1].Value;
            if (string.IsNullOrWhiteSpace(className))
            {
                className = "Future";
            }

            var callout = Regex.IsMatch(code.Substring(attribute, signature.Index), @"callout\s*=\s*true", RegexOptions.IgnoreCase) ? "true" : "false";
            var replacement = "public static void " + name + "(" + parameters + ")\n        {\n            AsyncRuntime.CheckFuture(\"" + className + "\", \"" + name + "\", \"" + Regex.Replace(parameters, @"[""\\\r\n]", " ") + "\");\n            Limits.recordFuture();\n            var __futureJob = AsyncRuntime.BeginJob(AsyncJobKind.Future, \"" + className + "\", \"" + name + "\");\n            AsyncRuntime.Enqueue(__futureJob, () => AsyncRuntime.RunFuture(" + callout + ", () => " + futureName + "(" + args + ")));\n        }\n\n        public static void " + futureName + "(" + parameters + ")\n        " + body;
            var methodStart = attribute + signature.Index;
            code = code.Substring(0, methodStart) + replacement + code.Substring(closeBrace + 1);
            searchFrom = methodStart + replacement.Length;
        }
    }

    private static string RewriteFieldTokens(string code)
    {
        var types = StandardTypeNames.Concat(CatalogSchemaSupport.GeneratedNames)
            .Concat(CanonicalTypes.Where(name => name.EndsWith("__c", StringComparison.OrdinalIgnoreCase) || name.EndsWith("__mdt", StringComparison.OrdinalIgnoreCase) || name.EndsWith("__e", StringComparison.OrdinalIgnoreCase)))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(name => name.Length)
            .ToList();
        // A type declared in this file hides the SObject of the same name.
        var declared = Regex.Matches(code, @"\b(?:class|enum|interface)\s+(\w+)").Select(m => m.Groups[1].Value).ToHashSet();
        types.RemoveAll(declared.Contains);
        // `for (UserRole userRole : ...)` hides the SObject of the same name inside the loop.
        List<(string Name, int Start, int End)> loops = null;
        if (code.Contains("foreach"))
        {
            var masked = SourceScanner.Mask(code, true);
            foreach (Match loop in Regex.Matches(masked, @"\bforeach\s*\(\s*([\w.]+)\s+(\w+)\s+in\b"))
            {
                var open = masked.IndexOf('(', loop.Index);
                var close = SourceScanner.FindClose(masked, open);
                if (close < 0) continue;
                var body = SourceScanner.NextNonSpace(masked, close + 1);
                if (body >= masked.Length) continue;
                var end = masked[body] == '{' ? SourceScanner.FindClose(masked, body) : masked.IndexOf(';', body);
                if (end > 0) (loops ??= new()).Add((loop.Groups[2].Value, close, end));
            }
        }

        var builder = new StringBuilder(code.Length);
        for (var i = 0; i < code.Length; i++)
        {
            if (code[i] == '"' || (code[i] == '@' && i + 1 < code.Length && code[i + 1] == '"'))
            {
                var verbatim = code[i] == '@';
                var start = i;
                i += verbatim ? 2 : 1;
                while (i < code.Length)
                {
                    if (!verbatim && code[i] == '\\')
                    {
                        i += 2;
                        continue;
                    }

                    if (code[i] == '"')
                    {
                        if (verbatim && i + 1 < code.Length && code[i + 1] == '"')
                        {
                            i += 2;
                            continue;
                        }

                        break;
                    }

                    i++;
                }

                builder.Append(code, start, Math.Min(i, code.Length - 1) - start + 1);
                continue;
            }

            var matched = false;
            foreach (var typeName in types)
            {
                if (i > 0 && (char.IsLetterOrDigit(code[i - 1]) || code[i - 1] == '_'))
                {
                    break;
                }

                if (i > 0 && code[i - 1] == '.' && !(i >= 7 && string.Compare(code, i - 7, "Schema.", 0, 7, StringComparison.Ordinal) == 0))
                {
                    break;
                }

                if (i + typeName.Length < code.Length &&
                    string.Compare(code, i, typeName, 0, typeName.Length, StringComparison.Ordinal) == 0 &&
                    code[i + typeName.Length] == '.')
                {
                    var memberStart = i + typeName.Length + 1;
                    var memberEnd = memberStart;
                    while (memberEnd < code.Length && (char.IsLetterOrDigit(code[memberEnd]) || code[memberEnd] == '_'))
                    {
                        memberEnd++;
                    }

                    var member = code.Substring(memberStart, memberEnd - memberStart);
                    var next = memberEnd;
                    while (next < code.Length && char.IsWhiteSpace(code[next])) next++;
                    if (member.Length > 0 && member != "SObjectType" && (next >= code.Length || code[next] != '('))
                    {
                        var at = i;
                        var local = loops?.FirstOrDefault(l => at > l.Start && at < l.End && l.Name.Equals(typeName, StringComparison.OrdinalIgnoreCase)).Name;
                        if (local != null)
                        {
                            builder.Append(local);
                            i += typeName.Length - 1;
                            matched = true;
                            break;
                        }


                        if (i >= 7 && string.Compare(code, i - 7, "Schema.", 0, 7, StringComparison.Ordinal) == 0)
                        {
                            builder.Length -= 7;
                        }

                        builder.Append("SchemaCatalog.GetType(\"").Append(CatalogSchemaSupport.ApiFor(typeName)).Append("\").getDescribe().fields.getMap().get(\"").Append(member).Append("\")");
                        i = memberEnd - 1;
                        matched = true;
                        break;
                    }
                }
            }

            if (!matched)
            {
                builder.Append(code[i]);
            }
        }

        return builder.ToString();
    }

    private static void WriteOrDelete(string path, string contents)
    {
        if (contents == null)
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }

            return;
        }

        File.WriteAllText(path, contents);
    }

    private static IEnumerable<string> SourceRoots(string apexDir)
    {
        yield return apexDir;
        var trimmed = apexDir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        if (string.Equals(Path.GetFileName(trimmed), "classes", StringComparison.OrdinalIgnoreCase))
        {
            var parent = Directory.GetParent(trimmed)?.FullName;
            if (parent != null)
            {
                yield return parent;
            }
        }
    }

    private static void FixGeneratedDirectory(string csharpDir)
    {
        var files = Directory.GetFiles(csharpDir, "*.cs");
        var collided = new HashSet<string>(StringComparer.Ordinal);
        foreach (var file in files)
        {
            var code = File.ReadAllText(file);
            foreach (var name in FindCollidingMembers(code))
            {
                collided.Add(name);
            }
        }

        var noArg = new HashSet<string>(StringComparer.Ordinal);
        foreach (var name in collided.Where(c => c is "name" or "ordinal"))
            if (files.Any(file => Regex.IsMatch(File.ReadAllText(file), @"(?:public|private|protected|internal|override|virtual|abstract|static)[^;{}()=]*[\w>\]?]\s+" + name + @"\s*\(\s*\)|(?m)^\s*[\w<>.?]+\s+" + name + @"\s*\(\s*\)\s*;")))
                noArg.Add(name);

        var collisions = ClassStructureSupport.Active && collided.Count > 0 ? Wide5ACompat.Scan(files.Select(File.ReadAllText).ToList(), collided) : null;
        foreach (var file in files)
        {
            var code = File.ReadAllText(file);
            foreach (var name in collided)
            {
                if (ClassStructureSupport.Active && ClassStructureSupport.IsRuntimeMethod(name)) continue;

                var masked = SourceScanner.Mask(code, true);
                code = Regex.Replace(code, $@"\b{Regex.Escape(name)}\s*\(", call =>
                {
                    if (masked[call.Index] == '\u0001') return call.Value;
                    if (Wide5CCompat.IsPlatformCall(code, call.Index, name)) return call.Value;
                    if (ClassStructureSupport.Active && call.Index > 0 && code[call.Index - 1] == '.')
                    {
                        var s = call.Index - 1;
                        while (s > 0 && (SourceScanner.IsIdent(code[s - 1]) || code[s - 1] == '.')) s--;
                        var path = code.Substring(s, call.Index - 1 - s);
                        if (path.Contains('.') && ClassStructureSupport.IsRuntimePath(path)) return call.Value;
                    }
                    if (Wide5ACompat.KeepsRuntimeName(collisions, name, code, call.Index, call.Index + call.Length - 1)) return call.Value;
                    // Enum.name() takes no argument and keeps its name beside a user name(value).
                    if (ClassStructureSupport.Active && name is "name" or "ordinal" && !noArg.Contains(name)
                        && SourceScanner.NextNonSpace(code, call.Index + call.Length) is var n && n < code.Length && code[n] == ')') return call.Value;

                    return name + "_m(";
                });
            }

            File.WriteAllText(file, code);
        }

        if (!NameResolutionSupport.Active) CanonicalizeGeneratedSymbols(files);
        foreach (var file in files)
        {
            var code = File.ReadAllText(file);
            code = FixStringComparisons(code);
            code = RewriteApexEquality(code);
            code = RenameShadowedDuplicateLocals(code);
            code = OutsideLiterals(code, @"(?<![\w\.])AccessLevel\.", "Apex.System.System.AccessLevel.");
            if (code.Contains("Trigger.new"))
                code = SourceScanner.Apply(code, Regex.Matches(SourceScanner.Mask(code, true), @"\bTrigger\.new\b").Select(m => (m.Index, m.Length, "Trigger.@new")).ToList());
            if (code.Contains("Database.Batchable<"))
            {
                code = Regex.Replace(code, @"public\s+((?:(?:virtual|override|abstract)\s+)*)[\w.]+(?:<[\w.<>,\s]+>)?\s+start\(Database\.BatchableContext", "public $1object start(Database.BatchableContext");
            }

            code = RewriteFutureMethods(code);
            code = Regex.Replace(code, @"(Soql\.(?:query|single|batchesAs)\w*<)(Location|Address)>", "${1}${2}SObject>");
            code = Regex.Replace(code, @"Soql\.query<>\(@""(FIND\b)", @"Sosl.find(@""$1");
            code = RewriteFieldTokens(code);
            code = MakeTopLevelTypesPublic(code);
            code = MakeTestMethodsPublic(code);
            code = MakeMembersVisibleToTests(code);
            code = RewriteForeachAssignments(code);
            code = RewriteNullableIntegerReturns(code);
            code = RewriteListObjectChecks(code);
            code = RewriteNullUnboxingCasts(code);
            code = RewriteMismatchedSObjectListCasts(code);
            code = RewriteObjectStringCasts(code);
            code = RewriteObjectReferenceCasts(code);
            if (Path.GetFileName(file) == "SchemaService.cs")
            {
                code = code.Replace(
                    "SObjectField field = sot.getDescribe().fields.getMap().get(fieldApiName);\n            return field.getDescribe().getName();",
                    "SObjectField field = sot.getDescribe().fields.getMap().get(fieldApiName);\n            if (field == null) throw new NullPointerException();\n            return field.getDescribe().getName();");
                code = code.Replace(
                    "DescribeFieldResult field = sot.getDescribe().fields.getMap().get(fieldApiName).getDescribe();",
                    "SObjectField described = sot.getDescribe().fields.getMap().get(fieldApiName);\n            if (described == null) throw new NullPointerException();\n            DescribeFieldResult field = described.getDescribe();");
            }
            if (Path.GetFileName(file) == "ComparableService.cs")
            {
                // DescribeFieldResult.getSObjectType() is the object that owns the field.
                // Polymorphic parents are resolved through the Name sObject, which carries Type.
                code = code.Replace(
                    "SObjectType parentSot = SchemaService.getFieldSObjectType(field);\n                        parentObjApiName = SchemaService.getSObjectName(parentSot);",
                    "parentObjApiName = \"Name\";");
            }

            if (Path.GetFileName(file) == "Selector.cs")
            {
                code = code.Replace("Map<string, int> countQueries", "Map<string, int?> countQueries");
                code = code.Replace("new Map<string, int>()", "new Map<string, int?>()");
                code = code.Replace("return countQueries.get(queryString);", "return countQueries.get(queryString).GetValueOrDefault();");
            }
            code = Regex.Replace(code, @"(\w+\.get\([^)]*\))\s*==\s*true", "Equals($1, true)");
            code = Regex.Replace(code, @"(\w+\.get\([^)]*\))\s*==\s*false", "Equals($1, false)");
            if (Path.GetFileName(file) == "Node.cs" && !code.Contains("public string Id"))
            {
                code = code.Replace("public string id", "public string Id { get => _id; set => _id = value; }\n        public string id");
            }

            if (Path.GetFileName(file) == "ParsingException.cs")
            {
                code = Regex.Replace(
                    code,
                    @"\[ApexSharpGenerated\]\s*public ParsingException\(string message, Exception e\) : base\(message, e\)\s*\{\s*\}",
                    string.Empty);
            }

            File.WriteAllText(file, code);
        }
    }

    private static void CanonicalizeGeneratedSymbols(string[] files)
    {
        var classes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var methods = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var members = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var exactMembers = new HashSet<string>(StringComparer.Ordinal);
        var enumMembers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (var runtimeType in RuntimeTypeNames)
        {
            classes.TryAdd(runtimeType, runtimeType);
        }

        foreach (var file in files)
        {
            var code = MaskStrings(File.ReadAllText(file), out _);
            foreach (Match match in Regex.Matches(code, @"\b(?:class|interface)\s+(\w+)"))
            {
                classes.TryAdd(match.Groups[1].Value, match.Groups[1].Value);
            }

            foreach (Match match in Regex.Matches(code, @"\b(?:public|private|protected|internal|static|\s)+[\w.<>,\?\[\]]+\s+(\w+)\s*\("))
            {
                methods.TryAdd(match.Groups[1].Value, match.Groups[1].Value);
            }

            foreach (Match match in Regex.Matches(code, @"\b(?:public|private|protected|internal)(?:\s+static)?(?:\s+readonly)?\s+(?!class|interface|enum)[\w.<>,\?\[\]]+\s+(\w+)\s*(=|;|\{)"))
            {
                members[match.Groups[1].Value] = match.Groups[1].Value;
                exactMembers.Add(match.Groups[1].Value);
            }

            foreach (Match match in Regex.Matches(code, @"(?m)^\s+(?:(?:public|private|protected|internal|static|readonly|const|new|override|virtual)\s+)*(?!class\b|interface\b|enum\b|void\b|return\b)[\w.<>,\?\[\]]+\s+(\w+)\s*(?:=|;|\{)"))
            {
                exactMembers.Add(match.Groups[1].Value);
            }

            foreach (Match match in Regex.Matches(code, @"\benum\s+(\w+)\s*\{([^}]+)\}", RegexOptions.Singleline))
            {
                var enumName = match.Groups[1].Value;
                var owner = Path.GetFileNameWithoutExtension(file);
                var qualifiedEnum = owner == enumName ? enumName : owner + "." + enumName;
                foreach (var part in match.Groups[2].Value.Split(','))
                {
                    var member = part.Trim().Split('=')[0].Trim();
                    if (Regex.IsMatch(member, @"^\w+$"))
                    {
                        members.TryAdd(member, member);
                        var qualified = qualifiedEnum + "." + member;
                        if (!enumMembers.ContainsKey(member))
                        {
                            enumMembers[member] = qualified;
                        }
                        else if (!string.Equals(enumMembers[member], qualified, StringComparison.Ordinal))
                        {
                            enumMembers[member] = null;
                        }
                    }
                }
            }
        }

        foreach (var file in files)
        {
            var original = File.ReadAllText(file);
            var code = MaskStrings(original, out var maskedStrings);
            var locals = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (Match match in Regex.Matches(code, @"\b(?!is\b|as\b|new\b|return\b)(?:[\w.<>,\?\[\]]+)\s+(\w+)\s*(=|;|,|\))"))
            {
                locals.TryAdd(match.Groups[1].Value, match.Groups[1].Value);
            }

            code = Regex.Replace(code, @"\b[A-Za-z_][A-Za-z0-9_]*\b", match =>
            {
                var lineStart = code.LastIndexOf('\n', Math.Max(0, match.Index - 1)) + 1;
                var line = code.Substring(lineStart, Math.Min(12, code.Length - lineStart)).TrimStart();
                if (line.StartsWith("using ") || line.StartsWith("namespace "))
                {
                    return match.Value;
                }

                var name = match.Value;
                var after = NextNonSpace(code, match.Index + name.Length);
                var before = PreviousNonSpace(code, match.Index - 1);

                if (after == '.' && classes.TryGetValue(name, out var className) &&
                    string.Equals(className, name, StringComparison.Ordinal))
                {
                    return className;
                }

                if (after == '.' && locals.TryGetValue(name, out var dottedLocal) &&
                    string.Equals(dottedLocal, name, StringComparison.Ordinal))
                {
                    return dottedLocal;
                }

                if (after == '.' && char.IsLower(name[0]) && locals.TryGetValue(name, out var localDotted))
                {
                    return localDotted;
                }

                if (after == '.' && char.IsUpper(name[0]) && classes.TryGetValue(name, out className))
                {
                    return className;
                }

                if (after == '.' && char.IsLower(name[0]) && classes.TryGetValue(name, out className) &&
                    RuntimeTypeNames.Contains(className) &&
                    className != "ID" &&
                    !(locals.TryGetValue(name, out var exactLocal) && string.Equals(exactLocal, name, StringComparison.Ordinal)))
                {
                    return className;
                }

                if (after == '.' && char.IsLower(name[0]) && classes.TryGetValue(name, out className) &&
                    char.IsLower(className[0]) &&
                    !string.Equals(className, name, StringComparison.Ordinal) &&
                    !exactMembers.Contains(name) &&
                    !(locals.TryGetValue(name, out var dottedExact) && string.Equals(dottedExact, name, StringComparison.Ordinal)))
                {
                    return className;
                }

                if (before == '.' && methods.TryGetValue(name, out var memberMethod) && after == '(')
                {
                    return memberMethod;
                }

                if (after == '(' && before != '.' && classes.TryGetValue(name, out var ctorName) &&
                    string.Equals(Path.GetFileNameWithoutExtension(file), ctorName, StringComparison.OrdinalIgnoreCase))
                {
                    return ctorName;
                }

                if (after == '(' && before != '.' && classes.TryGetValue(name, out var constructed) &&
                    PreviousWord(code, match.Index) == "new")
                {
                    return constructed;
                }

                if (after == '(' && methods.TryGetValue(name, out var methodName) && before != '.' &&
                    PreviousWord(code, match.Index) != "new")
                {
                    return methodName;
                }

                if (locals.TryGetValue(name, out var localName) &&
                    !IsTypePosition(code, match.Index, name.Length) &&
                    after != '.' &&
                    before != '.' &&
                    PreviousWord(code, match.Index) != "new" &&
                    !classes.ContainsKey(name) &&
                    !(after == '=' && (before == '{' || before == ',')))
                {
                    return localName;
                }

                return name;
            });

            code = QualifyEnumSwitchLabels(code, enumMembers);
            code = Regex.Replace(code, @"\b((?:Types\.)?\w+)\.values\s*\(\s*\)", match =>
            {
                var target = match.Groups[1].Value;
                if (target is "Types.DML" or "Types.SOQL" or "DML" or "SOQL")
                {
                    return $"ApexEnums.Values<{target}>()";
                }

                return match.Value;
            });
            File.WriteAllText(file, UnmaskStrings(code, maskedStrings));
        }
    }

    private static readonly string[] RuntimeTypeNames =
    {
        "Date", "Datetime", "Time", "String", "Integer", "Long", "Double", "Decimal", "Boolean",
        "ID", "SObject", "SObjectType", "SObjectField", "AccessLevel", "Type", "Blob", "Pattern",
        "Matcher", "Schema", "UserInfo", "Test", "System", "Database", "JSON", "Math", "Limits"
    };

    private static readonly string[] StandardTypeNames = CorpusApiSupport.WithGenerated(
    new[] {
        "Account", "Contact", "Opportunity", "Lead", "Case", "User", "Organization", "Task", "Event",
        "Campaign", "Product2", "Pricebook2", "PricebookEntry", "OpportunityLineItem", "ContentDocumentLink",
        "Order", "OrderItem", "CaseComment", "Note", "FeedItem", "Asset", "Contract", "RecordType", "Profile",
        "UserRole", "Group", "StaticResource", "Attachment", "ContentVersion", "ContentDocument", "QuickText",
        "AggregateResult", "Name", "SObject",
        "CampaignMember", "CampaignMemberStatus", "OpportunityContactRole", "OpportunityTeamMember",
        "OpportunityCompetitor", "OpportunityHistory", "AccountContactRelation", "AccountContactRole",
        "AccountTeamMember", "CaseContactRole", "CaseTeamMember", "GroupMember", "PermissionSet",
        "PermissionSetAssignment", "CustomPermission", "SetupEntityAccess", "EmailMessage", "EmailTemplate", "Quote", "QuoteLineItem", "QuoteDocument",
        "FeedComment", "Partner", "TaskRelation", "EventRelation", "Topic", "TopicAssignment", "WorkOrder",
        "Entitlement", "Solution", "ServiceContract", "ContractLineItem", "AssetRelationship", "Document", "Folder",
        "ApexClass", "ApexTrigger", "ApexPage", "AsyncApexJob", "CronTrigger", "CronJobDetail", "UserLicense", "BusinessHours", "Holiday",
        "ProcessDefinition", "ProcessNode", "ProcessInstance", "ProcessInstanceStep", "ProcessInstanceWorkitem", "ProcessInstanceHistory", "ObjectPermissions", "FieldPermissions"
    });

    private static string MakeTopLevelTypesPublic(string code)
    {
        return Regex.Replace(code, @"(?m)^    private (class|interface|enum) ", "    public $1 ");
    }

    private static string MakeMembersVisibleToTests(string code)
    {
        code = OutsideLiterals(code, @"\bprivate\b", "public");
        code = OutsideLiterals(code, @"\b(?:public|protected|internal)(?:\s+internal)?\s+(get|set)\b(?=\s*[;{])", "$1");
        code = OutsideLiterals(code, @"\b(readonly|static) public\b", "public $1");
        code = OutsideLiterals(code, @"(?m)^        (?!public\b)(?!static\s+\w+\s*\()(static|readonly|const) ", "        public $1 ");
        code = OutsideLiterals(code, @"(?m)^        (enum|class|interface) ", "        public $1 ");
        return code;
    }

    // String literals may contain words such as "private" and must keep them.
    private static string OutsideLiterals(string code, string pattern, string replacement)
    {
        if (!Regex.IsMatch(code, pattern)) return code;
        var masked = SourceScanner.Mask(code, true);
        return Regex.Replace(code, pattern, m => masked[m.Index] == '\u0001' ? m.Value : m.Result(replacement));
    }

    private static string RewriteForeachAssignments(string code)
    {
        return Regex.Replace(
            code,
            @"foreach \((\w+(?:<[^>]+>)?) (\w+) in ([^)]+)\)\s*\{",
            match =>
            {
                // A ')' inside a string literal of the source does not end the header.
                if (match.Groups[3].Value.Count(ch => ch == '"') % 2 == 1) return match.Value;
                var type = match.Groups[1].Value;
                var name = match.Groups[2].Value;
                var source = match.Groups[3].Value;
                var item = Wide4DCompat.LoopItem(code, name);
                return $"foreach ({type} {item} in {source})\n            {{\n                {type} {name} = {item};";
            });
    }

    private static string RewriteNamedSObjectConstructors(string code)
    {
        var output = new StringBuilder(code.Length);
        var i = 0;
        while (i < code.Length)
        {
            var next = code.IndexOf("new ", i, StringComparison.Ordinal);
            if (next < 0)
            {
                output.Append(code, i, code.Length - i);
                break;
            }

            output.Append(code, i, next - i);
            var nameStart = next + 4;
            var nameEnd = nameStart;
            while (nameEnd < code.Length && (char.IsLetterOrDigit(code[nameEnd]) || code[nameEnd] == '_' || (code[nameEnd] == '.' && string.CompareOrdinal(code, nameStart, "VisualforceComponents.", 0, 22) == 0)))
            {
                nameEnd++;
            }

            if (nameEnd < code.Length && code[nameEnd] == '(' && LooksLikeNamedArguments(code, nameEnd))
            {
                var close = FindMatchingParen(code, nameEnd);
                if (close > nameEnd)
                {
                    output.Append("new ");
                    output.Append(code, nameStart, nameEnd - nameStart);
                    output.Append(" {");
                    output.Append(code, nameEnd + 1, close - nameEnd - 1);
                    output.Append('}');
                    i = close + 1;
                    continue;
                }
            }

            output.Append(code, next, nameEnd - next);
            i = nameEnd;
        }

        return output.ToString();
    }

    private static bool LooksLikeNamedArguments(string code, int openParen)
    {
        var i = openParen + 1;
        while (i < code.Length && char.IsWhiteSpace(code[i]))
        {
            i++;
        }

        var start = i;
        while (i < code.Length && (char.IsLetterOrDigit(code[i]) || code[i] == '_'))
        {
            i++;
        }

        if (i == start)
        {
            return false;
        }

        while (i < code.Length && char.IsWhiteSpace(code[i]))
        {
            i++;
        }

        return i < code.Length && code[i] == '=' && (i + 1 >= code.Length || code[i + 1] != '=');
    }

    private static int FindMatchingParen(string code, int openParen)
    {
        var depth = 0;
        for (var i = openParen; i < code.Length; i++)
        {
            if (code[i] == '"')
            {
                i++;
                while (i < code.Length && code[i] != '"')
                {
                    if (code[i] == '\\')
                    {
                        i++;
                    }

                    i++;
                }

                continue;
            }

            if (code[i] == '(')
            {
                depth++;
            }
            else if (code[i] == ')')
            {
                depth--;
                if (depth == 0)
                {
                    return i;
                }
            }
        }

        return -1;
    }

    private static string MakeTestMethodsPublic(string code)
    {
        return Regex.Replace(
            code,
            @"\[Test\](?<attrs>(?:\s*\[[^\]]+\])*)\s+(?:(?:public|private|protected|internal)\s+)?(?<static>static\s+)?(?=(?:void|[\w.<>,\?\[\]]+)\s+\w+\s*\()",
            match => "[Test]" + match.Groups["attrs"].Value + "\n        public " + (match.Groups["static"].Success ? "static " : ""));
    }

    private static string QualifyEnumSwitchLabels(string code, Dictionary<string, string> enumMembers)
    {
        return Regex.Replace(code, @"\bcase\s+([\w\.]+)\s*:", match =>
        {
            var label = match.Groups[1].Value;
            var simple = label.Contains('.') ? label.Substring(label.LastIndexOf('.') + 1) : label;
            if (enumMembers.TryGetValue(simple, out var qualified) && qualified != null)
            {
                return "case " + qualified + ":";
            }

            return match.Value;
        });
    }

    private static char NextNonSpace(string text, int index)
    {
        while (index < text.Length && char.IsWhiteSpace(text[index])) index++;
        return index < text.Length ? text[index] : '\0';
    }

    private static char PreviousNonSpace(string text, int index)
    {
        while (index >= 0 && char.IsWhiteSpace(text[index])) index--;
        return index >= 0 ? text[index] : '\0';
    }

    private static string MaskStrings(string code, out List<string> strings)
    {
        strings = new List<string>();
        var output = new StringBuilder(code.Length);
        var i = 0;
        while (i < code.Length)
        {
            if (code[i] == '"' || (code[i] == '@' && i + 1 < code.Length && code[i + 1] == '"'))
            {
                var start = i;
                if (code[i] == '@')
                {
                    i += 2;
                    while (i < code.Length)
                    {
                        if (code[i] == '"' && i + 1 < code.Length && code[i + 1] == '"')
                        {
                            i += 2;
                            continue;
                        }

                        if (code[i] == '"')
                        {
                            i++;
                            break;
                        }

                        i++;
                    }
                }
                else
                {
                    i++;
                    while (i < code.Length)
                    {
                        if (code[i] == '\\' && i + 1 < code.Length)
                        {
                            i += 2;
                            continue;
                        }

                        if (code[i] == '"')
                        {
                            i++;
                            break;
                        }

                        i++;
                    }
                }

                output.Append('\uE000');
                output.Append(strings.Count);
                output.Append('\uE001');
                strings.Add(code.Substring(start, i - start));
                continue;
            }

            output.Append(code[i]);
            i++;
        }

        return output.ToString();
    }

    private static string UnmaskStrings(string code, List<string> strings)
    {
        return Regex.Replace(code, "\uE000(\\d+)\uE001", match => strings[int.Parse(match.Groups[1].Value)]);
    }

    public static string PostProcess(string csharp)
    {
        var sb = new StringBuilder(csharp.Length + 64);
        var i = 0;
        while (i < csharp.Length)
        {
            if (csharp[i] == '"')
            {
                var start = i;
                i++;
                while (i < csharp.Length)
                {
                    if (csharp[i] == '\\' && i + 1 < csharp.Length)
                    {
                        i += 2;
                        continue;
                    }

                    if (csharp[i] == '"')
                    {
                        i++;
                        break;
                    }

                    i++;
                }

                sb.Append(csharp, start, i - start);
                continue;
            }

            if (csharp[i] == '@' && i + 1 < csharp.Length && csharp[i + 1] == '"')
            {
                var start = i;
                i += 2;
                while (i < csharp.Length)
                {
                    if (csharp[i] == '"' && i + 1 < csharp.Length && csharp[i + 1] == '"')
                    {
                        i += 2;
                        continue;
                    }

                    if (csharp[i] == '"')
                    {
                        i++;
                        break;
                    }

                    i++;
                }

                sb.Append(csharp, start, i - start);
                continue;
            }

            sb.Append(csharp[i]);
            i++;
        }

        var rewritten = RewriteCode(sb.ToString(), csharp);
        rewritten = Regex.Replace(rewritten, @"COUNT\(\)\s*FROM", "COUNT() FROM", RegexOptions.IgnoreCase);
        rewritten = Regex.Replace(rewritten, @"Soql\.query<\w+>\(@""(SELECT\s+COUNT\(\)[^""]*)""", "Soql.countQuery(@\"$1\"", RegexOptions.IgnoreCase);
        rewritten = Regex.Replace(rewritten, @"Soql\.query<\w+>\(@""((?:SELECT)[^""]*\b(?:COUNT|SUM|AVG|MIN|MAX)\s*\([^""]*)""", "Soql.queryAggregate(@\"$1\"", RegexOptions.IgnoreCase);
        rewritten = rewritten.Replace("override string toString()", "string toString()").Replace("override public string toString()", "public string toString()");
        rewritten = FixApexProperties(rewritten);
        rewritten = FixPropertySetterAssignments(rewritten);
        rewritten = FixMapInitializers(rewritten);
        rewritten = FixBaseConstructorCalls(rewritten);
        rewritten = Regex.Replace(rewritten, @"\b(object|string|bool|int|decimal|Datetime|Date|ID|SObject|Intermediary|ParentRecordData|Exception)[ \t]+(?!(?:break|continue|return)\b)(\w+)\s*;", "$1 $2 = default;");
        rewritten = Regex.Replace(rewritten, @"Soql\.upsert\((\w+)\s+([A-Za-z_][\w\.]*)\)", "Soql.upsert($1, \"$2\")");
        rewritten = Regex.Replace(rewritten, @"(?m)^(\s*)undelete\s+(.+);", "$1Soql.undelete($2);");
        rewritten = RewriteNamedSObjectConstructors(rewritten);
        rewritten = RenameShadowingLocals(rewritten);
        rewritten = UsingSObjectsRegex.Replace(rewritten, "using Apex.SObjects;");
        if (!rewritten.Contains("using Apex.SObjects;"))
        {
            rewritten = rewritten.Replace("using Apex.System;", "using Apex.SObjects;\n    using Apex.System;");
        }

        rewritten = RewriteDoubleNumericLiterals(rewritten);
        return rewritten;
    }

    private static string RewriteCode(string masked, string original)
    {
        // masked currently contains original strings because we copied them; rewrite only outside strings
        var output = new StringBuilder(original.Length + 64);
        var i = 0;
        while (i < original.Length)
        {
            if (original[i] == '"' || (original[i] == '@' && i + 1 < original.Length && original[i + 1] == '"'))
            {
                var start = i;
                if (original[i] == '@')
                {
                    i += 2;
                    while (i < original.Length)
                    {
                        if (original[i] == '"' && i + 1 < original.Length && original[i + 1] == '"')
                        {
                            i += 2;
                            continue;
                        }

                        if (original[i] == '"')
                        {
                            i++;
                            break;
                        }

                        i++;
                    }
                }
                else
                {
                    i++;
                    while (i < original.Length)
                    {
                        if (original[i] == '\\' && i + 1 < original.Length)
                        {
                            i += 2;
                            continue;
                        }

                        if (original[i] == '"')
                        {
                            i++;
                            break;
                        }

                        i++;
                    }
                }

                output.Append(original, start, i - start);
                continue;
            }

            var nextString = NextStringStart(original, i);
            var chunk = original.Substring(i, nextString - i);
            chunk = chunk.Replace("=>", ",");
            chunk = Regex.Replace(chunk, @"\bSystem\.(AccessLevel|debug|now|today|assert|assertEquals|assertNotEquals|runAs)\b", "Apex.System.System.$1");
            chunk = Regex.Replace(chunk, @"\bSystem\.(Label|UUID|Url|RoundingMode|JSONParser|JSONToken|Request|Quiddity)\b", "$1");
            chunk = Regex.Replace(chunk, @"\bPage\.([A-Za-z_][\w]*)\b", "Page.get(\"$1\")");
            chunk = chunk.Replace("System.Assert.", "Assert.");
            chunk = Regex.Replace(chunk, @"(?<!@)\b(params|operator|ref|lock)\b", "@$1");
            chunk = ApexSObjectRegex.Replace(chunk, "SObject");
            chunk = ApexSObjectTypeRegex.Replace(chunk, "SObjectType");
            chunk = ApexSObjectFieldRegex.Replace(chunk, "SObjectField");
            chunk = ApexDateTimeTypeRegex.Replace(chunk, "Datetime");
            chunk = Regex.Replace(chunk, @"\bSystem\.(\w*Exception)\b", "$1");
            chunk = Regex.Replace(chunk, @"(?<!\(Type\))\btypeof\s*\(([^()]*)\)", "((Type)typeof($1))");
            chunk = Regex.Replace(chunk, @"\blong\.valueOf\s*\(", "Long.valueOf(");
            chunk = Regex.Replace(chunk, @"\bdecimal\.valueOf\s*\(", "Decimal.valueOf(");
            chunk = Regex.Replace(chunk, @"\bstring\.valueOfGmt\s*\(", "String.valueOfGmt(");
            chunk = Regex.Replace(chunk, @"\bstring\.valueOf\s*\(", "String.valueOf(");
            chunk = Regex.Replace(chunk, @"\bDecimal\b(?!\s*\.\s*valueOf)", "decimal");
            chunk = Regex.Replace(chunk, @"\bDisplayType\.id\b", "DisplayType.ID");
            chunk = Regex.Replace(chunk, @"\bDisplayType\.Reference\b", "DisplayType.REFERENCE");
            chunk = ApexIdTypeRegex.Replace(chunk, "ID");
            chunk = CanonicalizeTypeNames(chunk);
            chunk = chunk.Replace("Schema.SObjectType", "SObjectType")
                .Replace("Schema.SObjectField", "SObjectField")
                .Replace("Schema.DisplayType", "DisplayType")
                .Replace("Schema.DescribeFieldResult", "DescribeFieldResult")
                .Replace("Schema.DescribeSObjectResult", "DescribeSObjectResult")
                .Replace("Schema.ChildRelationship", "ChildRelationship")
                .Replace("Schema.RecordTypeInfo", "RecordTypeInfo")
                .Replace("Schema.SoapType", "SoapType");
            output.Append(chunk);
            i = nextString;
        }

        return output.ToString();
    }

    private static string CanonicalizeTypeNames(string chunk)
    {
        if (CanonicalTypes.Count == 0)
        {
            return chunk;
        }

        return Regex.Replace(chunk, @"\b[A-Za-z_][A-Za-z0-9_]*\b", match =>
        {
            var canonical = FindCanonicalType(match.Value);
            if (canonical == null)
            {
                return match.Value;
            }

            if (IsTypePosition(chunk, match.Index, match.Value.Length))
            {
                return canonical;
            }

            return match.Value;
        });
    }

    private static string FindCanonicalType(string identifier)
    {
        if (CatalogSchemaSupport.ClrFor(identifier) is { } generated && generated != identifier && string.Equals(generated, identifier, StringComparison.OrdinalIgnoreCase)) return generated;
        foreach (var typeName in CanonicalTypes)
        {
            if (string.Equals(typeName, identifier, StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(typeName, identifier, StringComparison.Ordinal))
            {
                return typeName;
            }
        }

        return null;
    }

    private static readonly HashSet<string> DeclarationModifiers = new(StringComparer.Ordinal)
    {
        "public", "private", "protected", "internal", "static", "readonly", "virtual", "override",
        "abstract", "sealed", "partial", "async", "const", "volatile", "extern", "unsafe", "event",
        "new", "as", "is", "return", "throw", "case", "ref", "out", "in", "params", "using", "namespace"
    };

    private static readonly HashSet<string> ProtectedKeywords = new(StringComparer.OrdinalIgnoreCase)
    {
        "typeof", "string", "object", "int", "bool", "base", "new", "is", "as", "class", "void", "true", "false", "null"
    };

    private static bool IsTypePosition(string text, int index, int length)
    {
        var identifier = text.Substring(index, length);
        if (ProtectedKeywords.Contains(identifier))
        {
            return false;
        }

        if (string.Equals(identifier, "case", StringComparison.OrdinalIgnoreCase) && IsSwitchLabel(text, index + length))
        {
            return false;
        }

        var after = index + length;
        while (after < text.Length && char.IsWhiteSpace(text[after]))
        {
            after++;
        }

        if (after < text.Length && text[after] == '<')
        {
            if (ClassStructureSupport.Active && Wide6BCompat.MemberBefore(text, index)) return false;
            if (ClassStructureSupport.Active && index >= 5 && string.CompareOrdinal(text, index - 5, "Soql.", 0, 5) == 0) return false;
            if (Wide6CCompat.IsComparison(text, after)) return false;
            return true;
        }

        var beforeDecl = index - 1;
        while (beforeDecl >= 0 && char.IsWhiteSpace(text[beforeDecl]))
        {
            beforeDecl--;
        }

        var declPrefix = text.Substring(Math.Max(0, beforeDecl - 10), Math.Max(0, beforeDecl - Math.Max(0, beforeDecl - 10) + 1));
        if (declPrefix.TrimEnd().EndsWith("class", StringComparison.Ordinal) ||
            declPrefix.TrimEnd().EndsWith("interface", StringComparison.Ordinal) ||
            declPrefix.TrimEnd().EndsWith("enum", StringComparison.Ordinal))
        {
            return true;
        }

        var previous = PreviousWord(text, index);
        if (previous == ">" || (previous != null && !DeclarationModifiers.Contains(previous)))
        {
            // The identifier after a type name is the declared variable, not another type.
            return false;
        }

        if (after < text.Length && (char.IsLetter(text[after]) || text[after] == '_' || text[after] == '@'))
        {
            var next = after;
            while (next < text.Length && (char.IsLetterOrDigit(text[next]) || text[next] == '_' || text[next] == '@'))
            {
                next++;
            }

            var nextWord = text.Substring(after, next - after);
            if (nextWord is "is" or "as" or "in")
            {
                return false;
            }

            if (nextWord is not ("get" or "set" or "class"))
            {
                return true;
            }
        }

        var before = index - 1;
        while (before >= 0 && char.IsWhiteSpace(text[before]))
        {
            before--;
        }

        if (before >= 0 && (text[before] == '<' || text[before] == ':') && after < text.Length && (text[after] == '>' || text[after] == ',' || text[after] == '{' || char.IsWhiteSpace(text[after]) || text[after] == '\n'))
        {
            return true;
        }

        if (before >= 0 && text[before] == ',' && InsideGenericArguments(text, index) &&
            after < text.Length && (text[after] == '>' || text[after] == ','))
        {
            return true;
        }

        if (before >= 0 && text[before] == ':')
        {
            // After a switch label the identifier starts a statement.
            var line = text.LastIndexOf('\n', before) + 1;
            if (Regex.IsMatch(text.Substring(line, before - line), @"^\s*(case\b|default$)")) return false;
            if (ClassStructureSupport.Active && after < text.Length && text[after] is ';' or ')' or ']' or '+' or '-' or '*' or '/' or '&' or '|' or '?' or '=' or '!' or '.') return false;
            return true;
        }

        if (before >= 0 && text[before] == '(' && after < text.Length && text[after] == ')')
        {
            var afterParen = after + 1;
            while (afterParen < text.Length && char.IsWhiteSpace(text[afterParen]))
            {
                afterParen++;
            }

            if (afterParen < text.Length && (char.IsLetter(text[afterParen]) || text[afterParen] == '(' || text[afterParen] == '@'))
            {
                return true;
            }
        }

        var prefixStart = Math.Max(0, index - 12);
        var prefix = text.Substring(prefixStart, index - prefixStart).TrimEnd();
        return prefix.EndsWith("new", StringComparison.Ordinal) ||
               prefix.EndsWith(" as", StringComparison.Ordinal) ||
               prefix.EndsWith(" is", StringComparison.Ordinal) ||
               prefix.EndsWith("as", StringComparison.Ordinal) ||
               prefix.EndsWith("is", StringComparison.Ordinal);
    }

    private static bool IsSwitchLabel(string text, int index)
    {
        while (index < text.Length && char.IsWhiteSpace(text[index]))
        {
            index++;
        }

        if (index >= text.Length || text[index] == '"')
        {
            return true;
        }

        for (var i = index; i < text.Length; i++)
        {
            var c = text[i];
            if (c == ':')
            {
                return true;
            }

            if (c is ';' or '{' or '}' or '=' or '(' or ')' or ',')
            {
                return false;
            }
        }

        return false;
    }

    private static string PreviousWord(string text, int index)
    {
        var end = index - 1;
        while (end >= 0 && char.IsWhiteSpace(text[end]))
        {
            end--;
        }

        if (end < 0)
        {
            return null;
        }

        if (text[end] == '>')
        {
            return ">";
        }

        if (!char.IsLetterOrDigit(text[end]) && text[end] != '_')
        {
            return null;
        }

        var start = end;
        while (start >= 0 && (char.IsLetterOrDigit(text[start]) || text[start] == '_'))
        {
            start--;
        }

        return text.Substring(start + 1, end - start);
    }

    private static bool InsideGenericArguments(string text, int index)
    {
        var depth = 0;
        for (var i = index - 1; i >= 0; i--)
        {
            if (text[i] == '>')
            {
                depth++;
            }
            else if (text[i] == '<')
            {
                if (depth == 0)
                {
                    return true;
                }

                depth--;
            }
            else if (text[i] is ';' or '{' or '}')
            {
                return false;
            }
        }

        return false;
    }

    private static string FixApexProperties(string code)
    {
        return Regex.Replace(
            code,
            @"(public|private|protected|internal)\s+([\w.<>,\s\?]+?)\s+(\w+)\s*\{\s*get;\s*set\s*\{",
            match =>
            {
                var accessibility = match.Groups[1].Value;
                var type = match.Groups[2].Value.Trim();
                var name = match.Groups[3].Value;
                return $"{accessibility} {type} _{name};\n        {accessibility} {type} {name}\n        {{\n            get {{ return _{name}; }}\n            set\n            {{";
            });
    }

    private static string FixPropertySetterAssignments(string code)
    {
        foreach (Match match in Regex.Matches(code, @"\b(\w+)\s+(\w+)\s*\{\s*get \{ return _(\w+); \}"))
        {
            var name = match.Groups[2].Value;
            var backing = match.Groups[3].Value;
            if (name != backing)
            {
                continue;
            }

            code = Regex.Replace(code, $@"(?<![\w\.]){Regex.Escape(name)}\s*=\s*value;", $"_{name} = value;");
        }

        return code;
    }

    private static string RenameShadowingLocals(string code)
    {
        var pattern = new Regex(@"\b([A-Za-z_][\w.<>,\?]*)\s+(\w+)\s*=\s*\2\s*\(");
        if (!NameResolutionSupport.Active) return pattern.Replace(code, "$1 $2 = this.$2(");
        if (!pattern.IsMatch(code)) return code;
        var masked = SourceScanner.Mask(code, true);
        return pattern.Replace(code, match =>
        {
            var name = match.Groups[2].Value;
            var receiver = "this";
            // Find the enclosing member; `this` is unavailable in static code.
            var open = -1;
            var depth = 0;
            for (var i = match.Index - 1; i >= 0; i--)
            {
                if (masked[i] == '}') depth++;
                else if (masked[i] == '{' && depth-- == 0)
                {
                    depth = 0;
                    var from = masked.LastIndexOfAny(new[] { ';', '{', '}' }, Math.Max(0, i - 1)) + 1;
                    var header = masked.Substring(from, i - from);
                    var type = Regex.Match(header, @"\bclass\s+(\w+)");
                    if (type.Success)
                    {
                        if (open < 0) break;
                        var member = masked.Substring(from, open - from);
                        member = member.Substring(member.LastIndexOfAny(new[] { ';', '}' }) + 1);
                        if (Regex.IsMatch(member, @"\bstatic\b")) receiver = type.Groups[1].Value;
                        break;
                    }

                    open = i;
                }
            }

            return $"{match.Groups[1].Value} {name} = {receiver}.{name}(";
        });
    }

    private static IEnumerable<string> FindCollidingMembers(string code)
    {
        var methodNames = Regex.Matches(code, @"\b(?:public|private|protected|internal)(?:\s+static)?\s+[\w.<>,\?\[\]]+\s+(\w+)\s*\(")
            .Select(m => m.Groups[1].Value)
            .ToHashSet(StringComparer.Ordinal);
        var fieldNames = Regex.Matches(code, @"\b(?:public|private|protected|internal)(?:\s+static)?(?:\s+readonly)?\s+[\w.<>,\?\[\]]+\s+(\w+)\s*(=|;)")
            .Select(m => m.Groups[1].Value)
            .ToHashSet(StringComparer.Ordinal);
        return methodNames.Intersect(fieldNames).Where(name => name is not ("get" or "set" or "class"));
    }

    private static string FixBaseConstructorCalls(string code)
    {
        return Regex.Replace(
            code,
            @"(public\s+\w+\s*\([^)]*\))\s*\{\s*base\(([^;]*)\);",
            "$1 : base($2)\n        {");
    }

    private static string FixMapInitializers(string code)
    {
        var output = new StringBuilder();
        var index = 0;
        while (index < code.Length)
        {
            var start = code.IndexOf("new Map<", index, StringComparison.Ordinal);
            if (start < 0)
            {
                output.Append(code, index, code.Length - index);
                break;
            }

            output.Append(code, index, start - index);
            var brace = code.IndexOf('{', start);
            var genericEnd = code.IndexOf('>', start);
            if (brace < 0 || genericEnd < 0 || brace > genericEnd + 3)
            {
                output.Append(code[start]);
                index = start + 1;
                continue;
            }

            var end = FindMatchingBrace(code, brace);
            if (end < 0)
            {
                output.Append(code, start, code.Length - start);
                break;
            }

            var inner = code.Substring(brace + 1, end - brace - 1);
            output.Append(code, start, brace - start + 1);
            output.Append(WrapMapPairs(inner));
            output.Append('}');
            index = end + 1;
        }

        return output.ToString();
    }

    private static int FindMatchingBrace(string code, int openIndex)
    {
        var depth = 0;
        for (var i = openIndex; i < code.Length; i++)
        {
            if (code[i] == '"')
            {
                i++;
                while (i < code.Length && code[i] != '"')
                {
                    if (code[i] == '\\') i++;
                    i++;
                }
                continue;
            }

            if (code[i] == '{') depth++;
            else if (code[i] == '}')
            {
                depth--;
                if (depth == 0) return i;
            }
        }

        return -1;
    }

    private static string WrapMapPairs(string inner)
    {
        var parts = new List<string>();
        var current = new StringBuilder();
        var depth = 0;
        var inString = false;
        for (var i = 0; i < inner.Length; i++)
        {
            var ch = inner[i];
            if (inString)
            {
                current.Append(ch);
                if (ch == '\\' && i + 1 < inner.Length)
                {
                    current.Append(inner[++i]);
                    continue;
                }

                if (ch == '"')
                {
                    inString = false;
                }

                continue;
            }

            if (ch == '"')
            {
                inString = true;
                current.Append(ch);
                continue;
            }

            if (ch == '<' && GenericSpan.End(inner, i) is var close and > 0)
            {
                current.Append(inner, i, close - i + 1);
                i = close;
                continue;
            }

            if (ch is '{' or '(') depth++;
            if (ch is '}' or ')') depth = Math.Max(0, depth - 1);
            if (ch == ',' && depth == 0)
            {
                parts.Add(current.ToString().Trim());
                current.Clear();
                continue;
            }

            current.Append(ch);
        }

        if (!string.IsNullOrWhiteSpace(current.ToString()))
        {
            parts.Add(current.ToString().Trim());
        }

        if (parts.Count == 0 || parts.Count % 2 != 0 || parts.Any(p => p.StartsWith("{")))
        {
            return inner;
        }

        var wrapped = new List<string>();
        for (var i = 0; i < parts.Count; i += 2)
        {
            wrapped.Add("{" + parts[i] + ", " + (parts[i + 1].Contains("new Map<") ? FixMapInitializers(parts[i + 1]) : parts[i + 1]) + "}");
        }

        return string.Join(", ", wrapped);
    }

    private static string RenameDuplicateLocals(string code)
    {
        var declarations = Regex.Matches(code, @"(?m)^[ \t]*(?:[A-Za-z_][\w\.<>,\?]*)\s+(\w+)\s*(=|;)")
            .Cast<Match>()
            .Where(match => match.Groups[1].Value is not ("get" or "set" or "class"))
            .OrderBy(match => match.Groups[1].Index)
            .ToList();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var serials = new Dictionary<string, int>(StringComparer.Ordinal);
        var text = code;
        var offset = 0;
        for (var i = 0; i < declarations.Count; i++)
        {
            var name = declarations[i].Groups[1].Value;
            if (!seen.Add(name))
            {
                serials.TryGetValue(name, out var serial);
                serial++;
                serials[name] = serial;
                var renamed = name + serial;
                var index = declarations[i].Groups[1].Index + offset;
                text = text.Remove(index, name.Length).Insert(index, renamed);
                offset += renamed.Length - name.Length;
                var tailStart = index + renamed.Length;
                var next = declarations.Skip(i + 1).FirstOrDefault(other => other.Groups[1].Value == name);
                var tailEnd = next == null ? text.Length : next.Groups[1].Index + offset;
                var middle = text.Substring(tailStart, tailEnd - tailStart);
                var replaced = Regex.Replace(middle, $@"\b{Regex.Escape(name)}\b", renamed);
                text = text.Substring(0, tailStart) + replaced + text.Substring(tailEnd);
                offset += replaced.Length - middle.Length;
            }
        }

        return text;
    }

    private static string RenameShadowedDuplicateLocals(string code)
    {
        var bodies = new List<(int Start, int End)>();
        foreach (Match match in Regex.Matches(code, @"\)\s*\{"))
        {
            var open = code.IndexOf('{', match.Index);
            var close = FindMatchingBrace(code, open);
            if (open >= 0 && close > open)
            {
                bodies.Add((open, close));
            }
        }

        var builder = new StringBuilder(code);
        foreach (var body in bodies.OrderByDescending(item => item.End - item.Start))
        {
            var slice = builder.ToString(body.Start, body.End - body.Start + 1);
            var rewritten = slice;
            foreach (Match declaration in Regex.Matches(slice, @"\b(?:SObjectType|Matcher)\s+(comparableSot|matcher)\b").Cast<Match>().Reverse())
            {
                var name = declaration.Groups[1].Value;
                var earlier = Regex.Matches(slice.Substring(0, declaration.Index), $@"\b(?:SObjectType|Matcher)\s+{name}\b").Count;
                if (earlier == 0)
                {
                    continue;
                }

                var renamed = name + (earlier + 1);
                var nameIndex = declaration.Index + declaration.Length - name.Length;
                rewritten = rewritten.Substring(0, nameIndex) + renamed + rewritten.Substring(nameIndex + name.Length);
                var head = rewritten.Substring(0, nameIndex + renamed.Length);
                var tail = Regex.Replace(rewritten.Substring(nameIndex + renamed.Length), $@"\b{name}\b(?!\s*\()", renamed);
                rewritten = head + tail;
            }

            if (rewritten != slice)
            {
                builder.Remove(body.Start, body.End - body.Start + 1);
                builder.Insert(body.Start, rewritten);
            }
        }

        return builder.ToString();
    }

    private static string RewriteApexEquality(string code)
    {
        if (ClassStructureSupport.Active) return ClassStructureSupport.RewriteEquality(code);
        var output = new StringBuilder();
        var index = 0;
        while (index < code.Length)
        {
            if (code[index] == '/' && index + 1 < code.Length && code[index + 1] == '/')
            {
                var start = index;
                while (index < code.Length && code[index] != '\n')
                {
                    index++;
                }

                output.Append(code, start, index - start);
                continue;
            }

            if (code[index] == '/' && index + 1 < code.Length && code[index + 1] == '*')
            {
                var start = index;
                index += 2;
                while (index + 1 < code.Length && !(code[index] == '*' && code[index + 1] == '/'))
                {
                    index++;
                }

                index = Math.Min(code.Length, index + 2);
                output.Append(code, start, index - start);
                continue;
            }

            if (code[index] == '"')
            {
                var start = index;
                index++;
                while (index < code.Length)
                {
                    if (code[index] == '\\' && index + 1 < code.Length)
                    {
                        index += 2;
                        continue;
                    }

                    if (code[index] == '"')
                    {
                        index++;
                        break;
                    }

                    index++;
                }

                output.Append(code, start, index - start);
                continue;
            }

            if (index + 1 < code.Length && (code.Substring(index, 2) == "==" || code.Substring(index, 2) == "!=") &&
                (index == 0 || code[index - 1] != '=') && (index + 2 >= code.Length || code[index + 2] != '='))
            {
                var op = code.Substring(index, 2);
                var leftEnd = output.Length;
                var scanned = output.ToString();
                var leftStart = FindExpressionStart(scanned, leftEnd);
                if (leftStart < leftEnd) leftStart += Wide4ACompat.OperandPrefix(scanned, leftStart, leftEnd);
                var rightEnd = FindExpressionEnd(code, index + 2);
                if (leftStart < leftEnd && rightEnd > index + 2)
                {
                    var leftRaw = output.ToString(leftStart, leftEnd - leftStart);
                    var left = leftRaw.Trim();
                    var prefix = string.Empty;
                    if (left.StartsWith("return ", StringComparison.Ordinal))
                    {
                        prefix = leftRaw.Substring(0, leftRaw.IndexOf("return", StringComparison.Ordinal)) + "return ";
                        left = left.Substring("return ".Length).Trim();
                    }

                    var right = code.Substring(index + 2, rightEnd - index - 2).Trim();
                    if (left.Length == 0 || right.Length == 0 || left.Contains("ApexEquals."))
                    {
                        output.Append(code[index]);
                        index++;
                        continue;
                    }

                    output.Length = leftStart;
                    var call = op == "==" ? "ApexEquals.Eq" : "ApexEquals.Neq";
                    output.Append(prefix).Append(call).Append('(').Append(left).Append(", ").Append(right).Append(')');
                    index = rightEnd;
                    continue;
                }
            }

            output.Append(code[index]);
            index++;
        }

        return output.ToString();
    }

    private static int FindExpressionStart(string text, int end)
    {
        var index = end - 1;
        while (index >= 0 && char.IsWhiteSpace(text[index]))
        {
            index--;
        }

        var depth = 0;
        while (index >= 0)
        {
            var ch = text[index];
            if (ch is ')' or ']' or '}')
            {
                depth++;
            }
            else if (ch is '(' or '[' or '{')
            {
                if (depth == 0)
                {
                    break;
                }

                depth--;
            }
            else if (depth == 0 && ch == '?' && index + 1 < text.Length && text[index + 1] == '.')
            {
                index--;
                continue;
            }
            else if (depth == 0 && ch == '>' && GenericSpan.Start(text, index) is var open and >= 0)
            {
                index = open - 1;
                continue;
            }
            else if (depth == 0 && (ch is ';' or ',' or '=' or '<' or '>' or '!' or '&' or '|' or '?' or ':'))
            {
                break;
            }

            index--;
        }

        return index + 1;
    }

    private static int FindExpressionEnd(string text, int start)
    {
        var index = start;
        while (index < text.Length && char.IsWhiteSpace(text[index]))
        {
            index++;
        }

        var depth = 0;
        while (index < text.Length)
        {
            var ch = text[index];
            if (ch == '"')
            {
                index++;
                while (index < text.Length && text[index] != '"')
                {
                    if (text[index] == '\\') index++;
                    index++;
                }
            }
            else if (ch is '(' or '[' or '{')
            {
                depth++;
            }
            else if (ch is ')' or ']' or '}')
            {
                if (depth == 0)
                {
                    break;
                }

                depth--;
            }
            else if (depth == 0 && ch == '?' && index + 1 < text.Length && text[index + 1] == '.')
            {
                index++;
                continue;
            }
            else if (depth == 0 && ch == '<' && GenericSpan.End(text, index) is var close and >= 0)
            {
                index = close + 1;
                continue;
            }
            else if (depth == 0 && (ch is ';' or ',' or '=' or '<' or '>' or '&' or '|' or '?' or ':'))
            {
                break;
            }

            index++;
        }

        return index;
    }

    private static string FixStringComparisons(string code)
    {
        var strings = new HashSet<string>(StringComparer.Ordinal);
        foreach (Match match in Regex.Matches(code, @"\bstring\s+(\w+)"))
        {
            strings.Add(match.Groups[1].Value);
        }

        if (strings.Count == 0) return code;
        string masked = null;
        return Regex.Replace(code, @"(?<![\w.])(\w+)\s*(<=|>=|<|>)\s*(\w+)\b(?!\s*[.(\[])", match =>
        {
            var left = match.Groups[1].Value;
            var op = match.Groups[2].Value;
            var right = match.Groups[3].Value;
            if (!strings.Contains(left) || !strings.Contains(right))
            {
                return match.Value;
            }

            masked ??= SourceScanner.Mask(code, true);
            if (masked[match.Index] != code[match.Index]) return match.Value;
            return $"string.CompareOrdinal({left}, {right}) {op} 0";
        });
    }

    private static string RewriteNullableIntegerReturns(string code)
    {
        code = Regex.Replace(code, @"\bint (compareNull|compareSupportedObjects|checkForNull)\(", "int? $1(");
        code = code.Replace("int result = compareNull", "int? result = compareNull");
        code = code.Replace("int nullResult = checkForNull", "int? nullResult = checkForNull");
        code = code.Replace("int result = checkForNull", "int? result = checkForNull");
        code = code.Replace("return nullResult;", "return nullResult.GetValueOrDefault();");
        if (code.Contains("int? result = compareNull", StringComparison.Ordinal))
        {
            code = code.Replace("return result;", "return result.GetValueOrDefault();");
        }

        if (code.Contains("int? result = checkForNull", StringComparison.Ordinal))
        {
            code = Regex.Replace(code, @"return result;\r?\n(\s*)\}\r?\n(\s*)else if \(ApexEquals\.Eq\(result, 0\)\)", "return result.GetValueOrDefault();\n$1}\n$2else if (ApexEquals.Eq(result, 0))");
            code = code.Replace("result = adjustForOrder(result,", "result = adjustForOrder(result.GetValueOrDefault(),");
            code = Regex.Replace(code, @"result = adjustForOrder\(result\.GetValueOrDefault\(\), order\);\r?\n\s*return result;", "result = adjustForOrder(result.GetValueOrDefault(), order);\n                    return result.GetValueOrDefault();");
        }

        return RewriteIntegerMethodsThatReturnNull(code);
    }

    private static string RewriteIntegerMethodsThatReturnNull(string code)
    {
        return Regex.Replace(code, @"\bint (\w+)\(([^)]*)\)(\s*)\{", match =>
        {
            var bodyStart = match.Index + match.Length;
            var depth = 1;
            var index = bodyStart;
            var inString = false;
            while (index < code.Length && depth > 0)
            {
                var current = code[index];
                if (inString)
                {
                    if (current == '\\' && index + 1 < code.Length)
                    {
                        index += 2;
                        continue;
                    }

                    if (current == '"')
                    {
                        inString = false;
                    }

                    index++;
                    continue;
                }

                if (current == '"')
                {
                    inString = true;
                }
                else if (current == '{')
                {
                    depth++;
                }
                else if (current == '}')
                {
                    depth--;
                }

                index++;
            }

            var body = code.Substring(bodyStart, Math.Max(0, index - bodyStart - 1));
            if (!Regex.IsMatch(body, @"\breturn\s+null\s*;"))
            {
                return match.Value;
            }

            return "int? " + match.Groups[1].Value + "(" + match.Groups[2].Value + ")" + match.Groups[3].Value + "{";
        });
    }

    private static string RewriteListObjectChecks(string code)
    {
        code = Regex.Replace(code, @"!\((\w+) is List<object>\)", "!ApexLists.IsList($1)");
        code = Regex.Replace(code, @"\((\w+) is List<object>\)", m =>
        {
            if (!ClassStructureSupport.Active) return "ApexLists.IsList(" + m.Groups[1].Value + ")";
            var lead = code.Substring(global::System.Math.Max(0, m.Index - 12), global::System.Math.Min(12, m.Index));
            return Regex.IsMatch(lead, @"\b(if|while)\s*$") ? "(ApexLists.IsList(" + m.Groups[1].Value + "))" : "ApexLists.IsList(" + m.Groups[1].Value + ")";
        });
        code = Regex.Replace(code, @"\(List<object>\)(\w+)", "ApexLists.AsObjectList($1)");
        return code;
    }

    private static string RewriteNullUnboxingCasts(string code)
    {
        code = WrapCast(code, "decimal", "ApexUnbox.ToDecimal");
        code = WrapCast(code, "int", "ApexUnbox.ToInt");
        code = Regex.Replace(code, @"decimal (\w+) = \(decimal\)(\w+);", "decimal $1 = ApexUnbox.ToDecimal($2).GetValueOrDefault();");
        code = Regex.Replace(code, @"\+= \(decimal\)(\w+);", "+= ApexUnbox.ToDecimal($1).GetValueOrDefault();");
        code = Regex.Replace(code, @"decimal (\w+) = ApexUnbox\.ToDecimal\(([^;]+)\);", match =>
            match.Groups[2].Value.Contains(".GetValueOrDefault()", StringComparison.Ordinal)
                ? match.Value
                : "decimal? " + match.Groups[1].Value + " = ApexUnbox.ToDecimal(" + match.Groups[2].Value + ");");
        code = Regex.Replace(code, @"int (\w+) = ApexUnbox\.ToInt\(([^;]+)\);", match =>
            match.Groups[2].Value.Contains(".GetValueOrDefault()", StringComparison.Ordinal)
                ? match.Value
                : "int? " + match.Groups[1].Value + " = ApexUnbox.ToInt(" + match.Groups[2].Value + ");");
        code = code.Replace("sum = currValue + newValue;", "sum = currValue.Value + newValue;");
        code = code.Replace("decimal calcCurrValue(decimal currValue, decimal newValue, decimal n)", "decimal calcCurrValue(decimal? currValue, decimal newValue, decimal n)");
        if (code.Contains("decimal calcCurrValue(decimal? currValue", StringComparison.Ordinal))
        {
            code = code.Replace("return currValue;", "return currValue.GetValueOrDefault();");
        }
        code = code.Replace("currValue = calcCurrValue(currValue, newValue, n);", "currValue = calcCurrValue(currValue, newValue, n);");
        if (code.Contains("decimal? n = ApexUnbox.ToDecimal", StringComparison.Ordinal))
        {
            code = code.Replace("return n;", "return n.GetValueOrDefault();");
        }
        code = code.Replace("Math.max(currValue, newValue)", "Math.max(currValue.Value, newValue)");
        code = code.Replace("Math.min(currValue, newValue)", "Math.min(currValue.Value, newValue)");
        code = Regex.Replace(code, @"return ApexUnbox\.ToInt\(([^;]+)\);", "return ApexUnbox.ToInt($1).GetValueOrDefault();");
        code = Regex.Replace(code, @"decimal\? (\w+) = (ApexUnbox\.ToDecimal\([^;]+GetValueOrDefault\(\)\);)", "decimal $1 = $2");
        code = code.Replace("calcCurrValue(currValue, newValue, n)", "calcCurrValue(currValue, newValue.GetValueOrDefault(), n)");
        code = code.Replace("sum = newValue;", "sum = newValue.GetValueOrDefault();");
        code = code.Replace("sum = currValue.Value + newValue;", "sum = currValue.Value + newValue.GetValueOrDefault();");
        code = code.Replace("decimal result = (decimal)obj1 - (decimal)obj2;", "decimal result = ApexUnbox.ToDecimal(obj1).GetValueOrDefault() - ApexUnbox.ToDecimal(obj2).GetValueOrDefault();");
        code = Regex.Replace(code, @"return (min|max);", "return $1.GetValueOrDefault();");
        return code;
    }

    private static string WrapCast(string code, string typeName, string helper)
    {
        var token = "(" + typeName + ")";
        var builder = new global::System.Text.StringBuilder();
        var i = 0;
        while (i < code.Length)
        {
            var at = code.IndexOf(token, i, StringComparison.Ordinal);
            if (at < 0)
            {
                builder.Append(code, i, code.Length - i);
                break;
            }

            builder.Append(code, i, at - i);
            var start = at + token.Length;
            var end = start;
            if (end < code.Length && code[end] == '(')
            {
                var depth = 0;
                do
                {
                    if (code[end] == '(') depth++;
                    else if (code[end] == ')') depth--;
                    end++;
                } while (end < code.Length && depth > 0);
            }
            else
            {
                while (end < code.Length && (char.IsLetterOrDigit(code[end]) || code[end] is '_' or '.' or '[' or ']' or '"' or '@'))
                {
                    end++;
                }

                if (end < code.Length && code[end] == '(')
                {
                    var depth = 0;
                    do
                    {
                        if (code[end] == '(') depth++;
                        else if (code[end] == ')') depth--;
                        end++;
                    } while (end < code.Length && depth > 0);
                }
            }

            if (end > start) end = CastOperandEnd(code, end);
            var operand = code.Substring(start, end - start);
            if (operand.Contains(".get(", StringComparison.Ordinal))
            {
                builder.Append(helper).Append('(').Append(operand).Append(')');
            }
            else
            {
                builder.Append(token).Append(operand);
            }

            i = end;
        }

        return builder.ToString();
    }

    private static string RewriteObjectStringCasts(string code)
    {
        code = Regex.Replace(code, @"\(string\)(fieldValue|obj1|obj2|queriedRecord\.Id)(?![\w.])", "ApexUnbox.ToApexString($1)");
        code = Regex.Replace(code, @"\(string\)\s*(?!new\b)(\w+(?:\.\w+)*)(?![\w\.\(]|\s+\()", "ApexCast.To<string>($1)");
        return code;
    }

    // Follows the rest of a postfix chain such as a.get(x).get(y), a[0] or a?.b.
    internal static string ExtendStringCasts(string code)
    {
        const string head = "ApexCast.To<string>(";
        var at = code.LastIndexOf(head, StringComparison.Ordinal);
        while (at >= 0)
        {
            var close = code.IndexOf(')', at + head.Length);
            if (close > 0 && Regex.IsMatch(code.Substring(at + head.Length, close - at - head.Length), @"^\w+(?:\.\w+)*$"))
            {
                var end = CastOperandEnd(code, close + 1);
                if (end > close + 1) code = code.Remove(close, 1).Insert(end - 1, ")");
            }

            at = at == 0 ? -1 : code.LastIndexOf(head, at - 1, StringComparison.Ordinal);
        }

        return code;
    }

    private static int CastOperandEnd(string code, int end)
    {
        string masked = null;
        while (end < code.Length)
        {
            var c = code[end];
            if (char.IsWhiteSpace(c))
            {
                var ahead = SourceScanner.NextNonSpace(code, end);
                if (ahead < code.Length && (code[ahead] == '.' || code[ahead] == '?' && ahead + 1 < code.Length && code[ahead + 1] == '.')) { end = ahead; c = code[end]; }
            }
            if (c is '(' or '[')
            {
                masked ??= SourceScanner.Mask(code, true);
                var close = SourceScanner.FindClose(masked, end);
                if (close < 0) return end;
                end = close + 1;
                continue;
            }

            var dot = c == '.' ? end + 1 : c == '?' && end + 1 < code.Length && code[end + 1] == '.' ? end + 2 : -1;
            if (dot < 0) return end;
            var next = SourceScanner.NextNonSpace(code, dot);
            dot = next;
            while (next < code.Length && (char.IsLetterOrDigit(code[next]) || code[next] is '_' or '@')) next++;
            if (next == dot) return end;
            end = next;
        }

        return end;
    }

    private static string RewriteObjectReferenceCasts(string code)
    {
        return Regex.Replace(Wide13BCompat.Casts(code), @"(?<![\w>])\((Name|StringParser|NumberParser|DateParser|BooleanParser|NullParser)\)(?!(?:is|as|instanceof)\b)(\w+)", "ApexCast.To<$1>($2)");
    }

    private static string RewriteMismatchedSObjectListCasts(string code)
    {
        return Regex.Replace(
            code,
            @"List<Account> queriedOpportunities = \(List<Account>\)",
            "List<SObject> queriedOpportunities = ");
    }

    private static int NextStringStart(string text, int start)
    {
        for (var i = start; i < text.Length; i++)
        {
            if (text[i] == '"')
            {
                return i;
            }

            if (text[i] == '@' && i + 1 < text.Length && text[i + 1] == '"')
            {
                return i;
            }
        }

        return text.Length;
    }

    private static readonly Regex ApexDoubleSuffixRegex = new(@"(\d*\.\d+)[mM]?[dD]\b", RegexOptions.Compiled);
    private static readonly Regex FloatingLiteralSuffixRegex = new(@"(\d*\.\d+)[mMdD]\b", RegexOptions.Compiled);
    private static readonly HashSet<string> DoubleCallKeywords = new(StringComparer.Ordinal)
    {
        "if", "while", "for", "foreach", "switch", "catch", "using", "lock", "return", "typeof", "sizeof", "nameof", "default"
    };

    private sealed class DoubleLiteralContext
    {
        public HashSet<string> DoubleNames { get; } = new(StringComparer.Ordinal);
        public Dictionary<string, List<string[]>> Methods { get; } = new(StringComparer.Ordinal);
    }

    private static void RewriteGeneratedDoubleLiterals(string csharpDir)
    {
        var files = Directory.GetFiles(csharpDir, "*.cs");
        if (files.Length == 0)
        {
            return;
        }

        var context = new DoubleLiteralContext();
        SeedRuntimeDoubleMethods(context);
        foreach (var file in files)
        {
            CollectDoubleLiteralContext(File.ReadAllText(file), context);
        }

        foreach (var file in files)
        {
            var original = File.ReadAllText(file);
            var rewritten = RewriteDoubleNumericLiterals(original, context);
            if (!string.Equals(original, rewritten, StringComparison.Ordinal))
            {
                File.WriteAllText(file, rewritten);
            }
        }
    }

    private static string RewriteDoubleNumericLiterals(string code, DoubleLiteralContext shared = null)
    {
        var masked = MaskStrings(code, out var strings);
        masked = ApexDoubleSuffixRegex.Replace(Wide21CCompat.Mark(masked), "$1m");
        var context = shared ?? new DoubleLiteralContext();
        if (shared == null)
        {
            SeedRuntimeDoubleMethods(context);
        }

        CollectDoubleLiteralContext(masked, context);
        masked = RewriteDoubleAssignments(masked, context);
        masked = RewriteDoubleReturns(masked);
        masked = RewriteDoubleMethodArguments(masked, context);
        masked = RewriteDoubleOperandLiterals(masked, context);
        masked = RewriteDoubleCollectionLiterals(masked);
        return UnmaskStrings(masked, strings);
    }

    private static void SeedRuntimeDoubleMethods(DoubleLiteralContext context)
    {
        AddDoubleMethod(context, "floor", "decimal");
        AddDoubleMethod(context, "ceil", "decimal");
        AddDoubleMethod(context, "round", "decimal");
        AddDoubleMethod(context, "mod", "double", "double");
        AddDoubleMethod(context, "abs", "double");
        AddDoubleMethod(context, "abs", "decimal");
        AddDoubleMethod(context, "abs", "int");
        AddDoubleMethod(context, "max", "double", "double");
        AddDoubleMethod(context, "min", "double", "double");
        AddDoubleMethod(context, "max", "decimal", "decimal");
        AddDoubleMethod(context, "min", "decimal", "decimal");
        AddDoubleMethod(context, "max", "int", "int");
        AddDoubleMethod(context, "min", "int", "int");
        AddDoubleMethod(context, "mod", "int", "int");
    }

    private static void CollectDoubleLiteralContext(string code, DoubleLiteralContext context)
    {
        foreach (Match match in Regex.Matches(code, @"\bdouble\??\s+(\w+)"))
        {
            context.DoubleNames.Add(match.Groups[1].Value);
        }

        foreach (Match match in Regex.Matches(code, @"\b(?:public|private|protected|internal|static|override|virtual|async|\s)+(?<ret>[\w.<>,\?\[\]]+)\s+(?<name>\w+)\s*\((?<args>[^)]*)\)"))
        {
            var name = match.Groups["name"].Value;
            if (name is "if" or "while" or "for" or "foreach" or "switch" or "catch" or "using")
            {
                continue;
            }

            AddDoubleMethod(context, name, ParseParameterTypes(match.Groups["args"].Value));
        }

        foreach (Match match in Regex.Matches(code, @"\b(?:public|private|protected|internal)\s+(?<name>\w+)\s*\((?<args>[^)]*)\)"))
        {
            AddDoubleMethod(context, match.Groups["name"].Value, ParseParameterTypes(match.Groups["args"].Value));
        }
    }

    private static void AddDoubleMethod(DoubleLiteralContext context, string name, params string[] parameterTypes)
    {
        if (!context.Methods.TryGetValue(name, out var overloads))
        {
            overloads = new List<string[]>();
            context.Methods[name] = overloads;
        }

        overloads.Add(parameterTypes);
    }

    private static string[] ParseParameterTypes(string args)
    {
        if (string.IsNullOrWhiteSpace(args))
        {
            return Array.Empty<string>();
        }

        return SplitArguments(args)
            .Select(parameter =>
            {
                var parts = parameter.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
                return parts.Length == 0 ? string.Empty : parts[0].TrimEnd('?');
            })
            .ToArray();
    }

    private static bool IsDoubleType(string typeName)
    {
        var trimmed = typeName.Trim().TrimEnd('?');
        return trimmed is "double" or "Double";
    }

    private static string RewriteDoubleAssignments(string code, DoubleLiteralContext context)
    {
        code = Regex.Replace(
            code,
            @"\bdouble\??\s+\w+\s*=\s*[^;]+",
            match => ToDoubleNumericLiterals(match.Value));

        foreach (var name in context.DoubleNames)
        {
            code = Regex.Replace(
                code,
                $@"(?<![\w\.]){Regex.Escape(name)}\s*(?:\+=|-=|\*=|/=|=(?!=))\s*[^;]+",
                match => ToDoubleNumericLiterals(match.Value));
            code = Regex.Replace(
                code,
                $@"\bthis\.{Regex.Escape(name)}\s*(?:\+=|-=|\*=|/=|=(?!=))\s*[^;]+",
                match => ToDoubleNumericLiterals(match.Value));
        }

        return code;
    }

    private static string RewriteDoubleReturns(string code)
    {
        var matches = Regex.Matches(code, @"\bdouble\??\s+\w+\s*\([^)]*\)\s*\{");
        if (matches.Count == 0)
        {
            return code;
        }

        var builder = new StringBuilder(code);
        foreach (Match match in matches.Cast<Match>().Reverse())
        {
            var openBrace = match.Index + match.Length - 1;
            var closeBrace = FindMatchingBrace(code, openBrace);
            if (closeBrace < 0)
            {
                continue;
            }

            var body = code.Substring(openBrace, closeBrace - openBrace + 1);
            var rewritten = Regex.Replace(body, @"\breturn\s+[^;]+;", returnMatch => ToDoubleNumericLiterals(returnMatch.Value));
            builder.Remove(openBrace, closeBrace - openBrace + 1);
            builder.Insert(openBrace, rewritten);
        }

        return builder.ToString();
    }

    private static string RewriteDoubleMethodArguments(string code, DoubleLiteralContext context)
    {
        var output = new StringBuilder(code.Length);
        for (var i = 0; i < code.Length; i++)
        {
            if (!IsIdentifierStart(code[i]))
            {
                output.Append(code[i]);
                continue;
            }

            var start = i;
            i++;
            while (i < code.Length && IsIdentifierPart(code[i]))
            {
                i++;
            }

            var name = code.Substring(start, i - start);
            var look = i;
            while (look < code.Length && char.IsWhiteSpace(code[look]))
            {
                look++;
            }

            if (look >= code.Length || code[look] != '(' || DoubleCallKeywords.Contains(name))
            {
                output.Append(name);
                i--;
                continue;
            }

            var close = FindMatchingParen(code, look);
            if (close < 0)
            {
                output.Append(name);
                i--;
                continue;
            }

            var argsText = code.Substring(look + 1, close - look - 1);
            var args = SplitArguments(argsText);
            for (var argIndex = 0; argIndex < args.Count; argIndex++)
            {
                args[argIndex] = RewriteDoubleMethodArguments(args[argIndex], context);
                if (ShouldUseDoubleArgument(context, name, args.Count, argIndex) && !Wide19CCompat.KeepsDecimal(code, start, name))
                {
                    args[argIndex] = ToDoubleNumericLiterals(args[argIndex]);
                }
            }

            output.Append(name);
            output.Append(code, i, look - i + 1);
            output.Append(string.Join(",", args));
            output.Append(')');
            i = close;
        }

        return output.ToString();
    }

    private static bool ShouldUseDoubleArgument(DoubleLiteralContext context, string methodName, int arity, int argIndex)
    {
        if (!context.Methods.TryGetValue(methodName, out var overloads) || overloads.Count == 0)
        {
            return false;
        }

        var matching = overloads.Where(item => item.Length == arity && argIndex < item.Length).ToList();
        if (matching.Count == 0)
        {
            return false;
        }

        var sawDouble = false;
        foreach (var parameterTypes in matching)
        {
            var typeName = parameterTypes[argIndex];
            if (IsDoubleType(typeName))
            {
                sawDouble = true;
                continue;
            }

            if (typeName is "decimal" or "Decimal" or "object" or "Object")
            {
                return false;
            }
        }

        return sawDouble;
    }

    private static string RewriteDoubleOperandLiterals(string code, DoubleLiteralContext context)
    {
        foreach (var name in context.DoubleNames)
        {
            code = Regex.Replace(
                code,
                $@"(?<![\w\.]){Regex.Escape(name)}\s*(?:==|!=|<=|>=|<|>|\+|-|\*|/)\s*-?(?:\d*\.\d+)[mMdD]\b",
                match => ToDoubleNumericLiterals(match.Value));
            code = Regex.Replace(
                code,
                $@"-?(?:\d*\.\d+)[mMdD]\b\s*(?:==|!=|<=|>=|<|>|\+|-|\*|/)\s*{Regex.Escape(name)}\b",
                match => ToDoubleNumericLiterals(match.Value));
        }

        return code;
    }

    private static string RewriteDoubleCollectionLiterals(string code)
    {
        code = Regex.Replace(
            code,
            @"new\s+List<double\??>\s*\{[^}]*\}",
            match => ToDoubleNumericLiterals(match.Value));
        code = Regex.Replace(
            code,
            @"new\s+Set<double\??>\s*\{[^}]*\}",
            match => ToDoubleNumericLiterals(match.Value));
        code = Regex.Replace(
            code,
            @"new\s+double\??\s*\[\s*\]\s*\{[^}]*\}",
            match => ToDoubleNumericLiterals(match.Value));
        return code;
    }

    private static string ToDoubleNumericLiterals(string expression)
    {
        return FloatingLiteralSuffixRegex.Replace(expression, "$1");
    }

    private static List<string> SplitArguments(string args)
    {
        var result = new List<string>();
        if (string.IsNullOrWhiteSpace(args))
        {
            return result;
        }

        var start = 0;
        var depth = 0;
        var genericDepth = 0;
        for (var i = 0; i < args.Length; i++)
        {
            var c = args[i];
            if (c is '(' or '{' or '[')
            {
                depth++;
            }
            else if (c is ')' or '}' or ']')
            {
                depth--;
            }
            else if (c == '<' && i > 0 && IsIdentifierPart(args[i - 1]))
            {
                genericDepth++;
            }
            else if (c == '>' && genericDepth > 0)
            {
                genericDepth--;
            }
            else if (c == ',' && depth == 0 && genericDepth == 0)
            {
                result.Add(args.Substring(start, i - start));
                start = i + 1;
            }
        }

        result.Add(args.Substring(start));
        return result;
    }

    private static bool IsIdentifierStart(char c) => char.IsLetter(c) || c == '_';

    private static bool IsIdentifierPart(char c) => char.IsLetterOrDigit(c) || c == '_';
}
