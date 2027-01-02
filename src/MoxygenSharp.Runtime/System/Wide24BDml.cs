using System.Text.RegularExpressions;

namespace Apex.System;

// Rules for custom relationship and external id fields during DML.
internal static class Wide24BDml
{
    private sealed record Link(string Field, string Label, string Target, string Prefix);

    private static readonly Dictionary<string, (DescribeSObjectResult Describe, Link[] Links)> Cache = new(StringComparer.OrdinalIgnoreCase);
    private static readonly HashSet<string> Standard = new(StringComparer.OrdinalIgnoreCase) { "Account", "Contact", "Opportunity", "Case", "Lead", "Campaign" };

    private static bool Known(string type) => type != null && (Standard.Contains(type) || Wide16CDescribe.IsDeclared(type)) && SchemaCatalog.Contains(type);

    private static Link[] LinksOf(string owner)
    {
        if (owner == null || !SchemaCatalog.Contains(owner)) return Array.Empty<Link>();
        var custom = owner.EndsWith("__c", StringComparison.OrdinalIgnoreCase);
        if (!custom && !SchemaCatalog.HasStandardCustomFields(owner)) return Array.Empty<Link>();
        var describe = SchemaCatalog.GetType(owner).getDescribe();
        if (Cache.TryGetValue(owner, out var hit) && ReferenceEquals(hit.Describe, describe)) return hit.Links;
        var found = new global::System.Collections.Generic.List<Link>();
        if (!custom || Wide16CDescribe.IsDeclared(owner))
            foreach (var token in describe.fields.getMap().Values)
            {
                var f = token.getDescribe();
                if (f.getType() != DisplayType.REFERENCE || !f.isCustom() || f.Metadata is not { } meta) continue;
                if (!meta.Is("Lookup") && !meta.Is("MasterDetail")) continue;
                var target = f.MetadataReferenceTo()?.Trim();
                if (!Known(target)) continue;
                found.Add(new Link(f.getName(), f.getLabel(), target, SchemaCatalog.GetType(target).getDescribe().getKeyPrefix()));
            }
        var links = found.ToArray();
        Cache[owner] = (describe, links);
        return links;
    }

    private static ID IdOf(object value)
    {
        if (value == null) return null;
        try { return DataCompatRuntime.AsId(value); } catch (global::System.Exception) { return null; }
    }

    internal static bool MayFail(SObject r) => r?.ApiName != null && LinksOf(r.ApiName).Length > 0 && Check(r, r.Id == null) != null;

    internal static Database.Error Check(SObject r, bool inserting)
    {
        if (r?.ApiName == null || StandardRecordDefaults.LenientWrites || StaticDataLoader.Wide23DLoading) return null;
        var links = LinksOf(r.ApiName);
        if (links.Length == 0) return null;
        SObject prior = null;
        if (inserting) { if (r.Id != null) return null; }
        else if (r.Id == null || (prior = CorpusApiRuntime.Stored(r.Id)) == null) return null;

        foreach (var link in links)
        {
            if (IdOf(r.GetStoredField(link.Field)) is not { } id) continue;
            var full = id.to15();
            var before = prior == null ? null : IdOf(prior.GetStoredField(link.Field))?.to15();
            if (before == full) continue;
            if (prior != null && full == r.Id.to15())
                return Wide11BCompat.Error(StatusCode.CIRCULAR_DEPENDENCY, "Hierarchy Constraint Violation", link.Field);
            if (link.Prefix != null && full.StartsWith(link.Prefix, StringComparison.Ordinal))
            {
                if (CorpusApiRuntime.IsDeleted(id)) return Wide11BCompat.Error(StatusCode.ENTITY_IS_DELETED, "entity is deleted");
                continue;
            }
            // Only an Id that names a stored record of another known object is refused.
            if (CorpusApiRuntime.Stored(id)?.ApiName is { } actual && Known(actual) && !SoqlCompat.Same(actual, link.Target))
                return Wide11BCompat.Error(StatusCode.FIELD_INTEGRITY_EXCEPTION, link.Label + ": id value of incorrect type: " + ID.valueOf(full), link.Field);
        }
        return null;
    }

    // Case-sensitive external ids match only rows with the same spelling.
    internal static List<SObject> Exact(DescribeFieldResult d, string type, string field, object value, string literal, List<SObject> found)
    {
        if (found == null || found.Count == 0 || d.Metadata?.CaseSensitive != true || value is not string text) return found;
        var rows = LocalDatabase.QueryHandler("SELECT Id, " + field + " FROM " + type + " WHERE " + field + " = '" + literal + "'", new Map<string, object>());
        return rows == null ? found : new List<SObject>(rows.Where(x => Convert.ToString(x.GetStoredField(field)) == text));
    }
}

internal static partial class FieldConstraints
{
    internal sealed partial class Batch
    {
        // A restored record may not repeat a unique value taken while it was deleted.
        internal Database.Error W24BRestore(ID id)
        {
            if (StandardRecordDefaults.LenientWrites || !CorpusApiRuntime.IsDeleted(id) || CorpusApiRuntime.Stored(id) is not { } row) return null;
            foreach (var field in For(row) ?? Array.Empty<DescribeFieldResult>())
            {
                if (!field.Metadata.Unique) continue;
                var name = field.getName();
                var value = row.GetStoredField(name);
                if (IsBlank(value)) continue;
                var values = Taken(row.ApiName, field);
                if (values.TryGetValue(Key(value), out var existing) && existing != Owner(id))
                    return Error(StatusCode.DUPLICATE_VALUE, "duplicate value found: " + name + " duplicates value on record with id: " + existing, name);
                values[Key(value)] = Owner(id);
            }
            return null;
        }
    }
}

internal sealed partial class Wide19MOrder
{
    // Rows read with TYPEOF list the foreign keys and then Id.
    private static string[] W24BLooseNames(SoqlCompat.Shape shape, string target, HashSet<string> chosen)
    {
        if (shape.Select.IndexOf("typeof", StringComparison.OrdinalIgnoreCase) < 0) return Array.Empty<string>();
        var names = new global::System.Collections.Generic.List<string>();
        foreach (Match m in Regex.Matches(shape.Select, @"\bTYPEOF\s+([A-Za-z_]\w*)", RegexOptions.IgnoreCase))
            if (SoqlCompat.Relationship(target, m.Groups[1].Value)?.getName() is { } link && !names.Contains(link)) { names.Add(link); chosen.Add(link); }
        if (names.Count == 0) return Array.Empty<string>();
        names.Add("Id");
        return names.ToArray();
    }
}
