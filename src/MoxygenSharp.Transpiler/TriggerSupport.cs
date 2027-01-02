using System.Text;
using System.Text.RegularExpressions;

namespace MoxygenSharp.Transpiler;

public sealed class TriggerSource
{
    public string Name { get; init; }
    public string ClassName { get; init; }
    public string SObjectName { get; init; }
    public List<string> Events { get; init; }
    public string ClassSource { get; init; }
}

public static class TriggerSupport
{
    private static readonly Regex Header = new(
        @"trigger\s+([A-Za-z_][\w]*)\s+on\s+([A-Za-z_][\w]*)\s*\(([^)]*)\)\s*\{",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    public static TriggerSource Rewrite(string source, Func<string, bool> taken = null)
    {
        var match = Header.Match(source ?? string.Empty);
        if (!match.Success)
        {
            throw new InvalidOperationException("Trigger header was not recognized");
        }

        var open = match.Index + match.Length - 1;
        var close = source.LastIndexOf('}');
        if (close <= open)
        {
            throw new InvalidOperationException("Trigger body was not recognized");
        }

        var body = source.Substring(open + 1, close - open - 1);
        var methods = Wide6BCompat.HoistTriggerMethods(ref body);
        if (Regex.IsMatch(body, @"\b(private|public|static|final)\b", RegexOptions.IgnoreCase))
        {
            var masked = SourceScanner.Mask(body, false);
            body = SourceScanner.Apply(body, Regex.Matches(masked, @"(?<![\w.])(?:(?:private|public|static|final)\s+)+(?=[A-Za-z_][\w.]*(?:\s*<[^;{}()]*>)?\s+[A-Za-z_]\w*\s*[=;])", RegexOptions.IgnoreCase)
                .Where(x => { var b = SourceScanner.PrevNonSpace(masked, x.Index - 1); return b < 0 || masked[b] is ';' or '{' or '}'; })
                .Select(x => (x.Index, x.Length, "")).ToList());
        }

        var events = match.Groups[3].Value
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(value => Regex.Replace(value, @"\s+", " ").Trim().ToLowerInvariant())
            .Where(value => value.Length > 0)
            .ToList();

        var name = match.Groups[1].Value;
        // Triggers live in their own namespace, so one may share its name with an object or class.
        var className = taken != null && taken(name) ? name + "__trigger" : name;
        var classSource = "public class " + className + " {\n    public static void run() {\n" + body + "\n    }\n" + methods + "}\n";
        return new TriggerSource
        {
            Name = name,
            ClassName = className,
            SObjectName = match.Groups[2].Value,
            Events = events,
            ClassSource = classSource
        };
    }

    public static string RegistrationSource(string ns, IEnumerable<TriggerSource> triggers)
    {
        var builder = new StringBuilder();
        builder.AppendLine("using System.Runtime.CompilerServices;");
        builder.AppendLine("using Apex.System;");
        builder.AppendLine();
        builder.AppendLine("namespace " + ns + ";");
        builder.AppendLine();
        builder.AppendLine("internal static class MoxygenTriggerRegistration");
        builder.AppendLine("{");
        builder.AppendLine("    [ModuleInitializer]");
        builder.AppendLine("    internal static void Register()");
        builder.AppendLine("    {");
        foreach (var trigger in triggers)
        {
            var events = string.Join(", ", trigger.Events.Select(item => "\"" + item + "\""));
            builder.AppendLine("        global::Apex.System.TriggerDispatcher.Register(\"" + trigger.Name + "\", \"" + trigger.SObjectName + "\", new[] { " + events + " }, " + (trigger.ClassName ?? trigger.Name) + ".run);");
        }

        builder.AppendLine("    }");
        builder.AppendLine("}");
        return builder.ToString();
    }
}
