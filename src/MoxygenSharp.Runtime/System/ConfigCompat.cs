using System.Text.RegularExpressions;

namespace Apex.System;

// Backs custom metadata accessors, SOQL limit exemptions and picklist query semantics.
public static class ConfigCompat
{
    private static readonly Regex Literals = new(@"'(?:\\.|[^'\\])*'", RegexOptions.Compiled);
    private static readonly Regex FromObject = new(@"\bfrom\s+(\w+__mdt)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex Words = new(@"\w+", RegexOptions.Compiled);

    // Custom metadata queries are exempt from SOQL limits unless they select a long text area.
    internal static void RecordQuery(string query, int rows, bool subqueries = true)
    {
        if (Limits.Quiet) return;
        if (IsExempt(query)) { Limits.AddQueryRows(rows); return; }
        if (subqueries) Limits.RecordQuery(query, rows);
        else Limits.recordQuery(rows);
    }

    private static bool IsExempt(string query)
    {
        if (query == null || !query.Contains("__mdt", StringComparison.OrdinalIgnoreCase)) return false;
        var text = Literals.Replace(query, "''");
        var from = FromObject.Match(text);
        if (!from.Success) return false;
        var fields = SchemaCatalog.GetType(from.Groups[1].Value)?.getDescribe()?.fields?.getMap();
        if (fields == null) return true;
        foreach (Match word in Words.Matches(text.Substring(0, from.Index)))
        {
            if (word.Value.EndsWith("__c", StringComparison.OrdinalIgnoreCase)
                && fields.get(word.Value)?.getDescribe()?.Metadata?.Is("LongTextArea") == true) return false;
        }

        return true;
    }

    private static IEnumerable<SObject> MetadataRows(string type) =>
        LocalDatabase.QueryHandler?.Invoke("SELECT " + string.Join(", ", Wide16CSettings.MetadataFields(FieldNames(type), type)) + " FROM " + type, new Map<string, object>())
        ?? (IEnumerable<SObject>)Array.Empty<SObject>();

    private static IEnumerable<string> FieldNames(string type) =>
        SchemaCatalog.GetType(type).getDescribe().fields.getMap().Values.Select(f => f.getDescribe().getName()).Distinct(StringComparer.OrdinalIgnoreCase);

    private static T Typed<T>(SObject row) where T : SObject, new()
    {
        if (row is T typed) return typed;
        var copy = new T();
        foreach (var field in row.getPopulatedFieldsAsMap()) copy.put(field.Key, field.Value);
        return copy;
    }

    private static string MetadataKey(SObject row) =>
        Convert.ToString(row.GetStoredField("QualifiedApiName") ?? row.GetStoredField("DeveloperName") ?? row.GetStoredField("Name"));

    public static Map<string, T> AllMetadata<T>(string type) where T : SObject, new()
    {
        var all = new Map<string, T>();
        foreach (var row in MetadataRows(type))
        {
            var key = MetadataKey(row);
            if (key != null) all.put(key, Wide16CSettings.Wide23DMetadata(Typed<T>(row)));
        }

        return all;
    }

    // Accepts a record Id, DeveloperName or QualifiedApiName.
    public static T FindMetadata<T>(string type, string key) where T : SObject, new()
    {
        if (string.IsNullOrWhiteSpace(key)) return null;
        var rows = MetadataRows(type).ToArray();
        var match = rows.FirstOrDefault(r => string.Equals(MetadataKey(r), key, StringComparison.Ordinal)
                || string.Equals(Convert.ToString(r.GetStoredField("DeveloperName")), key, StringComparison.Ordinal))
            ?? rows.FirstOrDefault(r => SameId(r.Id?.ToString(), key));
        return match == null ? null : Wide16CSettings.Wide23DMetadata(Typed<T>(match));
    }

    // Metadata.Operations.retrieve ignores case, unlike getInstance.
    internal static SObject RetrieveMetadata(string type, string key) =>
        MetadataRows(type).FirstOrDefault(r => string.Equals(MetadataKey(r), key, StringComparison.OrdinalIgnoreCase)
            || string.Equals(Convert.ToString(r.GetStoredField("DeveloperName")), key, StringComparison.OrdinalIgnoreCase)) is { } match ? Typed<SObject>(match) : null;

    private static bool SameId(string id, string key) =>
        id != null && key.Length is 15 or 18 && id.Length >= 15 && string.CompareOrdinal(id, 0, key, 0, 15) == 0;

    // INCLUDES: any listed option matches when all of its ';'-separated values are selected.
    public static bool Includes(object stored, IEnumerable<string> options)
    {
        var selected = Split(Convert.ToString(stored));
        foreach (var option in options)
        {
            var wanted = Split(option);
            if (wanted.Count == 0 ? selected.Count == 0 : wanted.IsSubsetOf(selected)) return true;
        }

        return false;
    }

    private static HashSet<string> Split(string value) =>
        new((value ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries), StringComparer.OrdinalIgnoreCase);

    // Custom picklists sort in their defined order; undefined values follow, alphabetically.
    public static object SortKey(SObject record, string path, object value)
    {
        if (record == null || path == null || value is not string text || !path.EndsWith("__c", StringComparison.OrdinalIgnoreCase)) return value;
        var dot = path.LastIndexOf('.');
        var owner = record;
        if (dot > 0)
        {
            foreach (var part in path.Substring(0, dot).Split('.')) owner = owner?.getSObject(part);
            path = path.Substring(dot + 1);
        }

        var rank = owner?.getSObjectType()?.getDescribe()?.fields?.getMap()?.get(path)?.getDescribe()?.PicklistRank(text);
        return rank == null ? value : rank.Value.ToString("D6") + text;
    }
}

public partial class DescribeFieldResult
{
    internal int? PicklistRank(string value)
    {
        if (field.Type != DisplayType.PICKLIST || field.PicklistValues is not { Length: > 0 } values) return null;
        var index = Array.FindIndex(values, v => string.Equals(v, value, StringComparison.OrdinalIgnoreCase));
        return index < 0 ? values.Length : index;
    }
}

public static partial class Formula
{
    public static List<FormulaRecalcResult> recalculateFormulas(IEnumerable<SObject> records)
    {
        if (records == null) throw new NullPointerException("Argument cannot be null.");
        var results = new List<FormulaRecalcResult>();
        foreach (var record in records)
        {
            var errors = new List<FormulaRecalcFieldError>();
            if (record != null) FormulaRuntime.Recalculate(record, errors);
            record?.ShowRecalculated();
            results.add(new FormulaRecalcResult(record, errors));
        }

        return results;
    }
}

public class FormulaRecalcResult
{
    private readonly SObject record;
    private readonly List<FormulaRecalcFieldError> errors;

    internal FormulaRecalcResult(SObject record, List<FormulaRecalcFieldError> errors)
    {
        this.record = record;
        this.errors = errors;
    }

    public SObject getSObject() => record;
    public List<FormulaRecalcFieldError> getErrors() => errors;
    public bool isSuccess() => errors.size() == 0;
}

public class FormulaRecalcFieldError
{
    private readonly string field;
    private readonly string message;

    internal FormulaRecalcFieldError(string field, string message)
    {
        this.field = field;
        this.message = message;
    }

    public string getFieldName() => field;
    public string getFieldError() => message;
}

public static partial class FormulaRuntime
{
    // Unlike Apply, in-memory values on the record win over stored ones.
    internal static void Recalculate(SObject record, List<FormulaRecalcFieldError> errors)
    {
        var fields = record.getSObjectType()?.getDescribe()?.fields?.getMap();
        if (fields == null) return;
        var stored = record.Id == null ? null : LocalDatabase.GetById(record.Id);
        var source = record;
        if (stored != null)
        {
            source = stored.CopyRecord();
            foreach (var pair in record.getPopulatedFieldsAsMap())
            {
                if (pair.Value is not SObject && pair.Value is not global::System.Collections.IList) source.put(pair.Key, pair.Value);
            }

            foreach (var pair in record.GetParents()) source.putSObject(pair.Key, pair.Value);
        }

        foreach (var token in fields.Values)
        {
            var describe = token.getDescribe();
            if (!describe.isCalculated()) continue;
            if (describe.IsRollup()) { record.put(describe.getName(), RollupRuntime.Read(record, describe.getName())); continue; }
            var definition = Definition(record.ApiName, describe.getName());
            if (definition == null) continue;
            var evaluation = EvaluateForRecalc(source, definition, describe.getName(), errors);
            if (evaluation.Supported) record.PutRecalculated(describe.getName(), Recalculated(evaluation.Value, definition, record, stored));
            else errors.add(new FormulaRecalcFieldError(describe.getName(), "Unable to evaluate formula"));
        }
        MarkRecalculated(record);
    }
}
