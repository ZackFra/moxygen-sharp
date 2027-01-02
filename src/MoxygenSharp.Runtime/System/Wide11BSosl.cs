using System.Text.RegularExpressions;
using Apex.System;
using Rows = Apex.System.List<Apex.System.SObject>;

namespace Apex.ApexSharp;

public static partial class Sosl
{
    private static readonly Regex PlainFields = new(@"^\s*[A-Za-z_][\w.]*(?:\s*,\s*[A-Za-z_][\w.]*)*\s*$", RegexOptions.Compiled);

    private static void CheckReturning(string target, string fields, bool dynamic)
    {
        if (!dynamic) return;
        var soql = $"SELECT {(fields.Length == 0 ? "Id" : fields)} FROM {target}";
        SoqlCompat.ValidateCustomFields(soql);
        Wide7BCompat.CheckQuery(soql);
    }

    // Fixed search results carry only the requested fields.
    private static Rows ProjectFixed(string target, string fields, Rows kept)
    {
        if (kept.Count == 0 || LocalDatabase.QueryHandler == null || !SchemaCatalog.Contains(target)) return kept;
        if (fields.Length == 0) fields = "Id";
        if (!W23BProjectable(fields)) return kept;
        var binds = new Map<string, object> { ["mxfixed"] = new Apex.System.List<object>(kept.Select(r => (object)r.Id)) };
        Rows found;
        var soql = $"SELECT {fields} FROM {target} WHERE Id IN :mxfixed";
        try { found = Database.queryWithBinds(soql, binds, Apex.System.System.AccessLevel.SYSTEM_MODE); }
        catch (global::System.Exception) { return kept; }
        if (found == null) return kept;
        var wanted = new global::System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Id" };
        foreach (var item in SoqlCompat.Split(fields))
        {
            var f = Regex.Replace(item, @"^\w+\s*\(\s*([\w.]+)\s*\)$", "$1");
            wanted.Add(f);
            if (f.Contains('.') && SoqlCompat.Relationship(target, f[..f.IndexOf('.')]) is { } rel) wanted.Add(rel.getName());
        }
        if (ProjectNamespace.Prefix == null) foreach (var r in found)
            if (r != null)
                foreach (var extra in r.RawFields.Select(p => p.Key).Where(k => !wanted.Contains(k)).ToArray()) r.DropField(extra);
        var byId = new Dictionary<string, SObject>();
        foreach (var r in found) if (r?.Id != null) byId[r.Id.to15()] = r;
        return new Rows(kept.Select(r => byId.TryGetValue(r.Id.to15(), out var shown) ? shown : r));
    }
}

public static partial class Soql
{
    private static T Upsertable<T>(T record) where T : SObject => record ?? throw new NullPointerException("Attempted to upsert a null list");
}
