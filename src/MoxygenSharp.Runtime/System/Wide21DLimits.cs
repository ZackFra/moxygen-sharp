using System.Globalization;
using System.Text.RegularExpressions;

namespace Apex.System;

public static partial class Limits
{
    internal static bool InLocator => inLocator;

    internal static bool HasChildSubquery(string soql) => CountChildSubqueries(soql) > 0;
}

public partial class Database
{
    private static void CheckRecycleBin(ICollection ids)
    {
        if (ids == null) throw new NullPointerException("Argument 1 cannot be null");
        if (ids.Count == 0) throw new UnexpectedException("MISSING_ARGUMENT: emptyRecycleBin called with a batch of 0 ids to delete; must specify at least 1 id");
    }

    private static readonly Regex Aggregate = new(@"^\s*(?:COUNT|COUNT_DISTINCT|SUM|AVG|MIN|MAX)\s*\(", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    // Creating a cursor is free; each fetch costs a query and the rows it returns.
    private static Cursor OpenCursor(string query, Map<string, object> binds, global::Apex.System.System.AccessLevel level)
    {
        if (query != null && SoqlCompat.Parse(query)?.Select is { } select && Aggregate.IsMatch(select)) throw new QueryException("Query contains aggregate expressions, these are not permitted in cursor queries");
        if (Limits.HasChildSubquery(query)) throw new QueryException("Query contains aggregate relationships, these are not permitted in cursor queries");
        return new Cursor(Limits.Unmetered(() => queryWithBinds(query, binds, level)));
    }

    public partial class QueryLocator
    {
        private bool read;

        private QueryLocatorIterator Reader()
        {
            var rows = records();
            if (evaluated == null) return new QueryLocatorIterator(rows);
            // A locator is read once; later iterators start exhausted.
            if (read) return new QueryLocatorIterator(new List<SObject>());
            read = true;
            return new QueryLocatorIterator(rows) { Total = rows.Count };
        }

        public IEnumerator<SObject> GetEnumerator()
        {
            var it = Reader();
            while (it.hasNext()) yield return it.next();
        }
    }

    public partial class QueryLocatorIterator
    {
        internal int Total;
        private int loaded, taken;

        // A locator loads its rows in pages of 200, and each page counts as query rows.
        public override bool hasNext()
        {
            if (taken >= loaded && loaded < Total)
            {
                var page = global::System.Math.Min(200, Total - loaded);
                loaded += page;
                Limits.AddQueryRows(page);
            }
            return base.hasNext();
        }

        public override SObject next()
        {
            var row = base.next();
            taken++;
            return row;
        }
    }
}

public static partial class ApexPages
{
    public partial class StandardSetController
    {
        private bool fromLocator, loaded;

        // A controller over a locator loads one page on first use and again after each move.
        private void Load()
        {
            if (!fromLocator || loaded) return;
            loaded = true;
            Limits.AddQueryRows(global::System.Math.Max(0, global::System.Math.Min(pageSize, records.Count - (pageNumber - 1) * pageSize)));
        }

        private void Moved()
        {
            if (!loaded) return;
            loaded = false;
            Load();
        }

        private List<SObject> Page()
        {
            Load();
            return new List<SObject>(records.Skip((pageNumber - 1) * pageSize).Take(pageSize));
        }
    }
}

public static partial class EventBusRuntime
{
    private static readonly Regex EventFrom = new(@"\bfrom\s+(\w+(?:__e|ErrorEvent|ChangeEvent))\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static string runType;
    private static int runIndex;

    private static bool IsPlatformEvent(string name) => IsEvent(name) || string.Equals(name, "BatchApexErrorEvent", StringComparison.OrdinalIgnoreCase) || string.Equals(name, "FlowExecutionErrorEvent", StringComparison.OrdinalIgnoreCase);

    internal static void CheckQueryable(string soql)
    {
        if (soql == null || Limits.Quiet) return;
        if (soql.IndexOf("__e", StringComparison.OrdinalIgnoreCase) < 0 && soql.IndexOf("Event", StringComparison.OrdinalIgnoreCase) < 0) return;
        var m = EventFrom.Match(DataCompatRuntime.Mask(soql));
        if (!m.Success) return;
        var name = m.Groups[1].Value;
        if (name.EndsWith("ChangeEvent", StringComparison.OrdinalIgnoreCase) && SchemaCatalog.Contains(name[..^"ChangeEvent".Length]))
            throw new QueryException("entity type " + SchemaCatalog.GetType(name[..^"ChangeEvent".Length]).getDescribe().getName() + "ChangeEvent does not support query");
        if (string.Equals(name, "FlowExecutionErrorEvent", StringComparison.OrdinalIgnoreCase)) throw new QueryException("entity type FlowExecutionErrorEvent does not support query");
        if (!IsPlatformEvent(name) || !SchemaCatalog.Contains(name)) return;
        throw new QueryException("entity type " + SchemaCatalog.GetType(m.Groups[1].Value).getDescribe().getName() + " does not support query");
    }

    internal static void CheckInsert(SObject record)
    {
        if (record != null && IsPlatformEvent(record.ApiName) && !StandardRecordDefaults.LenientWrites)
            throw new DmlException("Argument must be of internal sObject type. use insertAsync() or insertImmediate() instead");
    }

    // Events inside a generic list are accepted without being delivered.
    internal static List<Database.SaveResult> InsertSkippingEvents(List<SObject> records, Func<List<SObject>, List<Database.SaveResult>> insert)
    {
        if (records == null || records.Count == 0) return null;
        var found = false;
        foreach (var r in records) if (r != null && IsPlatformEvent(r.ApiName)) { found = true; break; }
        if (!found || StandardRecordDefaults.LenientWrites) return null;
        var kept = new List<SObject>(records.Where(r => r == null || !IsPlatformEvent(r.ApiName)));
        List<Database.SaveResult> saved;
        if (kept.Count == 0) { Limits.recordDml(records.Count); saved = new(); }
        else { saved = insert(kept); Limits.AddDmlRows(records.Count - kept.Count); }
        var all = new List<Database.SaveResult>();
        var at = 0;
        foreach (var r in records) all.add(r == null || !IsPlatformEvent(r.ApiName) ? saved[at++] : new Database.SaveResult { success = true });
        return all;
    }

    private static int NextIndex(string name)
    {
        // Result ids count within each run of consecutive events of one type.
        runIndex = string.Equals(runType, name, StringComparison.OrdinalIgnoreCase) ? runIndex + 1 : 0;
        runType = name;
        return runIndex;
    }

    internal static string StandardEventPrefix(string name) => name switch
    {
        "BatchApexErrorEvent" => "1QQ", "AsyncOperationEvent" => "0Xw", "AssetTokenEvent" => "0Li", _ => null
    };

    private static void CheckStandardNeeds(SObject e, List<Database.Error> errors)
    {
        if (errors.Count > 0 || !string.Equals(e.ApiName, "FlowExecutionErrorEvent", StringComparison.OrdinalIgnoreCase)) return;
        foreach (var field in new[] { "EventIdentifier", "EventDate", "InterviewStartDate" })
        {
            if (e.GetStoredField(field) != null) continue;
            var error = new Database.Error { statusCode = StatusCode.REQUIRED_FIELD_MISSING, message = "You must enter a value: " + field };
            error.AddField(field);
            errors.add(error);
            return;
        }
    }
}

public partial class SObject
{
    // Delivered events carry numbers rounded to the field's scale.
    internal void ScaleEventNumbers()
    {
        if (!EventBusRuntime.IsEvent(ApiName)) return;
        foreach (var key in fields.Keys.ToArray())
        {
            if (fields[key] is not (decimal or int or long or double) || !key.EndsWith("__c", StringComparison.OrdinalIgnoreCase)) continue;
            var field = SoqlCompat.Field(ApiName, key);
            if (field?.Metadata == null || field.getType() != DisplayType.DOUBLE) continue;
            var scale = field.getScale();
            if (scale is < 0 or > 18) continue;
            var number = Convert.ToDecimal(fields[key], CultureInfo.InvariantCulture);
            if (scale == 0 && number == decimal.Truncate(number)) continue;
            fields[key] = decimal.Round(decimal.Round(number, scale, MidpointRounding.AwayFromZero) + new decimal(0, 0, 0, false, (byte)scale), scale);
        }
    }
}
