using System.Text.RegularExpressions;

namespace Apex.System;

// The namespace declared in sfdx-project.json. The runtime stores unprefixed names, accepts
// either spelling and reports the prefixed one to user code.
public static class ProjectNamespace
{
    public static string Prefix { get; private set; }
    private static string lead;
    private static Regex anywhere;

    public static void Register(string prefix)
    {
        Prefix = string.IsNullOrEmpty(prefix) ? null : prefix;
        lead = Prefix == null ? null : Prefix + "__";
        anywhere = Prefix == null ? null : new Regex(@"(?<!\w)" + Regex.Escape(lead) + @"(?=[A-Za-z](?:\w*?[^_])?__(?:c|r|e|mdt|b|x|s|pc|pr|Share|History|Feed|ChangeEvent|kav)\b)", RegexOptions.IgnoreCase);
    }

    internal static bool Is(string name) => Prefix != null && string.Equals(Prefix, name, StringComparison.OrdinalIgnoreCase);

    private static bool Own(string name)
    {
        var cut = name.IndexOf("__", StringComparison.Ordinal);
        return cut > 0 && name.IndexOf("__", cut + 2, StringComparison.Ordinal) < 0;
    }

    public static string Local(string name) =>
        lead != null && name != null && name.Length > lead.Length && name.StartsWith(lead, StringComparison.OrdinalIgnoreCase) && Own(name.Substring(lead.Length))
            ? name.Substring(lead.Length) : name;

    public static string Qualified(string name) => lead != null && name != null && Own(name) ? lead + name : name;

    internal static string LocalQuery(string soql) =>
        anywhere != null && soql != null && soql.Contains(lead, StringComparison.OrdinalIgnoreCase) ? anywhere.Replace(soql, "") : soql;

    private static readonly Regex PrefixFilter = new(@"(?<=\bNamespacePrefix\s*(?:=|!=|<>)\s*)(?:'(\w+)'|:(\w+))", RegexOptions.IgnoreCase);

    // The project's own metadata is stored without a namespace, so filtering on its prefix matches those rows.
    internal static string LocalPrefixFilter(string soql, Map<string, object> binds) =>
        Prefix == null || soql == null || !soql.Contains("NamespacePrefix", StringComparison.OrdinalIgnoreCase) ? soql
        : PrefixFilter.Replace(soql, m => Is(m.Groups[1].Success ? m.Groups[1].Value : SoqlCompat.TryBind(binds, m.Groups[2].Value, out var v) ? v as string : null) ? "null" : m.Value);

    internal static readonly IEqualityComparer<string> Comparer = new NameComparer();

    private sealed class NameComparer : IEqualityComparer<string>
    {
        public bool Equals(string a, string b) => StringComparer.OrdinalIgnoreCase.Equals(Local(a), Local(b));
        public int GetHashCode(string s) => StringComparer.OrdinalIgnoreCase.GetHashCode(Local(s));
    }
}

public partial class DescribeSObjectResult { public string MxName() => ProjectNamespace.Qualified(getName()); }
public partial class DescribeFieldResult { public string MxName() => ProjectNamespace.Qualified(getName()); }
public partial class SObjectType { public string MxName() => ProjectNamespace.Qualified(getName()); }

public static class JsonAccessRules
{
    private static readonly HashSet<string> NoSerialize = new(StringComparer.OrdinalIgnoreCase);
    private static readonly HashSet<string> NoDeserialize = new(StringComparer.OrdinalIgnoreCase);

    public static void Register(string type, bool serialize, bool deserialize)
    {
        if (!serialize) NoSerialize.Add(type);
        if (!deserialize) NoDeserialize.Add(type);
    }

    internal static void CheckSerialize(global::System.Type type) => Check(NoSerialize, type, "Serialization");
    internal static void CheckDeserialize(global::System.Type type) => Check(NoDeserialize, type, "Deserialization");

    private static void Check(HashSet<string> denied, global::System.Type type, string action)
    {
        if (denied.Count == 0 || type == null || type.Assembly == typeof(JsonAccessRules).Assembly) return;
        var name = ApexExceptions.QualifiedName(type);
        if (denied.Contains(name)) throw new JSONException($"Type cannot be {(action == "Serialization" ? "serialized" : "deserialized")}");
    }
}
