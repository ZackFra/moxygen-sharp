using System.Globalization;
using System.Text.RegularExpressions;

namespace Apex.System
{

public static partial class ApexMath
{
    // Fixes the type of a conditional argument so min and max overload resolution is unambiguous.
    public static ApexInteger Arg(ApexInteger value) => value;
    public static ApexLong Arg(ApexLong value) => value;
    public static ApexDouble Arg(ApexDouble value) => value;
    public static ApexDecimal Arg(ApexDecimal value) => value;
}

public static class SoqlWide3
{
    private const RegexOptions I = RegexOptions.IgnoreCase | RegexOptions.Compiled | RegexOptions.CultureInvariant;
    private static readonly Regex GluedGroup = new(@"(?<![\w.:])(?:where|and|or|not)(?=\()", I);
    private static readonly Regex ConvertZone = new(@"(?<![\w.])convertTimezone\s*\(\s*([\w.]+)\s*\)", I);
    private static readonly Regex Literal = new(@"'(?:\\.|[^'\\])*'", RegexOptions.Compiled);
    private const string Lit = @"'(?:\\.|[^'\\])*'";
    private static readonly Regex InList = new(@"(?<![\w.])(in)\s*\(\s*(" + Lit + @"(?:\s*,\s*" + Lit + @")*)\s*\)", I);
    private static readonly Regex Compare = new(@"(?<![\w.:])(\w+)\s*(?:=|!=|<>|<=|>=|<|>)\s*(:\s*(\w+))", I);

    public static string Space(string soql)
    {
        if (soql != null && soql.IndexOf('(') >= 0)
        {
            var masked = DataCompatRuntime.Mask(soql);
            var edits = new List<(int, int, string)>();
            foreach (Match m in GluedGroup.Matches(masked)) edits.Add((m.Index + m.Length, 0, " "));
            // The engine evaluates date functions in GMT.
            foreach (Match m in ConvertZone.Matches(masked)) edits.Add((m.Index, m.Length, m.Groups[1].Value));
            soql = SoqlCompat.Apply(soql, edits);
        }
        return soql;
    }

    internal static string Prepare(string soql, Map<string, object> binds)
    {
        soql = Space(soql);
        // The engine parser does not read escaped quotes inside literals, so they travel as binds.
        static bool Escaped(string t) => t.Contains("\\'") || t.Contains("\\\\");
        if (binds != null && Escaped(soql))
        {
            var text = soql;
            var k = 0;
            static string Unescape(string lit, bool like = false) => Regex.Replace(lit.Substring(1, lit.Length - 2), @"\\(.)", e => e.Groups[1].Value switch { "\\" when like => "\\\\", "n" => "\n", "r" => "\r", "t" => "\t", "%" => "\\%", "_" => "\\_", var c => c });
            soql = text = InList.Replace(text, m =>
            {
                if (!Escaped(m.Value)) return m.Value;
                var name = "mxtext" + k++;
                var values = new List<string>();
                foreach (Match item in Literal.Matches(m.Groups[2].Value)) values.Add(Unescape(item.Value));
                binds[name] = values;
                return m.Groups[1].Value + " :" + name;
            });
            soql = Literal.Replace(text, m =>
            {
                if (!Escaped(m.Value) || !Regex.IsMatch(text.Substring(0, m.Index), @"(?:(?:=|!=|<>|<=|>=|<|>|\blike)\s*)$", RegexOptions.IgnoreCase)) return m.Value;
                var name = "mxtext" + k++;
                binds[name] = Unescape(m.Value, text.Substring(0, m.Index).TrimEnd().EndsWith("like", StringComparison.OrdinalIgnoreCase));
                return ":" + name;
            });
        }

        if (binds == null || !binds.Any(p => p.Value is Date)) return soql;
        var shape = SoqlCompat.Parse(soql);
        if (shape == null) return soql;
        var swaps = new List<(int, int, string)>();
        var n = 0;
        foreach (Match m in Compare.Matches(DataCompatRuntime.Mask(soql)))
        {
            if (!SoqlCompat.TryBind(binds, m.Groups[3].Value, out var bound) || bound is not Date day) continue;
            if (SoqlCompat.Field(shape.From, m.Groups[1].Value)?.getType() != DisplayType.DATETIME) continue;
            // A Date compared with a Datetime field stands for midnight.
            var name = "mxday" + n++;
            binds[name] = day.toDateTime().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);
            swaps.Add((m.Groups[2].Index, m.Groups[2].Length, ":" + name));
        }
        return SoqlCompat.Apply(soql, swaps);
    }
}

// Read-only setup rows that mirror the standard status picklists.
internal static class StatusRows
{
    private static readonly (string Type, string Owner, string Field, string[] Fallback)[] Kinds =
    {
        ("OpportunityStage", "Opportunity", "StageName", new[] { "Prospecting", "Closed Won", "Closed Lost" }),
        ("LeadStatus", "Lead", "Status", new[] { "Open - Not Contacted", "Working - Contacted", "Closed - Converted", "Closed - Not Converted" }),
        ("CaseStatus", "Case", "Status", new[] { "New", "Working", "Escalated", "Closed" }),
        ("TaskStatus", "Task", "Status", new[] { "Not Started", "In Progress", "Completed", "Waiting on someone else", "Deferred" }),
        ("TaskPriority", "Task", "Priority", new[] { "High", "Normal", "Low" }),
    };

    internal static void Prepare(string soql)
    {
        if (soql.IndexOf("Stat", StringComparison.OrdinalIgnoreCase) < 0 && soql.IndexOf("Stage", StringComparison.OrdinalIgnoreCase) < 0 && soql.IndexOf("Priority", StringComparison.OrdinalIgnoreCase) < 0) return;
        var from = DataCompatRuntime.FromObject(soql);
        for (var k = 0; k < Kinds.Length; k++)
        {
            var kind = Kinds[k];
            if (!string.Equals(from, kind.Type, StringComparison.OrdinalIgnoreCase)) continue;
            if (!SchemaCatalog.Contains(kind.Type) || CorpusApiRuntime.All(kind.Type).Any()) return;
            var entries = SoqlCompat.Field(kind.Owner, kind.Field)?.getPicklistValues()?.Where(e => e.isActive()).ToList();
            var values = entries is { Count: > 0 }
                ? entries.Select(e => (Value: e.getValue(), Label: e.getLabel() ?? e.getValue(), Default: e.isDefaultValue())).ToList()
                : kind.Fallback.Select(v => (Value: v, Label: v, Default: false)).ToList();
            var chosen = values.FindIndex(v => v.Default);
            if (chosen < 0) chosen = kind.Type == "TaskPriority" ? global::System.Math.Max(0, values.FindIndex(v => v.Value == "Normal")) : 0;
            for (var i = 0; i < values.Count; i++)
            {
                var (value, label, _) = values[i];
                var row = SchemaCatalog.NewSObject(kind.Type);
                row.Id = ID.valueOf(SchemaCatalog.GetType(kind.Type).getKeyPrefix() + "STS" + k + (i + 1).ToString("00000000"));
                row.put("ApiName", value);
                row.put("MasterLabel", label);
                row.put("SortOrder", i + 1);
                bool Has(string s) => value.Contains(s, StringComparison.OrdinalIgnoreCase);
                switch (kind.Type)
                {
                    case "OpportunityStage":
                        var won = Has("won");
                        var closed = won || Has("closed") || Has("lost");
                        var category = won ? "Closed" : closed ? "Omitted" : "Pipeline";
                        row.put("IsActive", true);
                        row.put("IsClosed", closed);
                        row.put("IsWon", won);
                        row.put("DefaultProbability", won ? 100m : closed ? 0m : StandardRecordDefaults.StageProbability.GetValueOrDefault(value, 10m));
                        row.put("ForecastCategory", won ? "Closed" : closed ? "Omitted" : "Pipeline");
                        row.put("ForecastCategoryName", category);
                        break;
                    case "LeadStatus":
                        row.put("IsDefault", i == chosen);
                        row.put("IsConverted", (Has("converted") && !Has("not converted")) || Has("qualified") && !Has("unqualified") && !Has("disqualified"));
                        break;
                    case "TaskPriority":
                        row.put("IsDefault", i == chosen);
                        row.put("IsHighPriority", Has("high"));
                        break;
                    default:
                        row.put("IsDefault", i == chosen);
                        row.put("IsClosed", Has("closed") || Has("completed"));
                        break;
                }
                StandardValueSets.ApplyStatus(row, kind.Owner, kind.Field, value);
                LocalDatabase.StoreHandler(row);
            }
            return;
        }
    }
}

}
namespace Apex.System
{
    public partial class SObject
    {
        public string MxApiName => GetStoredField("ApiName") as string ?? get("ApiName") as string;
    }
}
