using System.Diagnostics;
using System.Runtime.CompilerServices;

namespace Apex.System;

// DML writes only the Id back to the caller's record. Defaults, auto-numbers and
// lookups resolved through an external id stay in the database.
internal static class Wide16BDml
{
    private static readonly bool Shared = Environment.GetEnvironmentVariable("MOXYGEN_SHARED_TRIGGER_ROWS") == "1";
    [ThreadStatic] private static HashSet<SObject> active;

    internal static T Keep<T>(List<SObject> records, Func<T> run)
    {
        List<(SObject, List<(string, string, string)>)> cut = null;
        if (records != null && !Shared && CorpusApiRuntime.IsDeletedHandler != null)
            foreach (var r in records)
                if (r?.TruncateForSave() is { } c) (cut ??= new()).Add((r, c));
        if (cut == null) return Hold(records, run);
        try { return Hold(records, run); }
        finally { Wide23BDml.Done(); foreach (var (r, c) in cut) r.RestoreTruncated(c); }
    }

    private static T Hold<T>(List<SObject> records, Func<T> run)
    {
        if (Shared || records == null || records.Count == 0 || CorpusApiRuntime.IsDeletedHandler == null) return run();
        List<(SObject Record, SObject.CallerState State)> held = null;
        foreach (var r in records)
        {
            if (r?.ApiName == null || active?.Contains(r) == true) continue;
            if (r.HoldCallerState() is not { } state) continue;
            (active ??= new HashSet<SObject>(ReferenceEqualityComparer.Instance)).Add(r);
            (held ??= new()).Add((r, state));
        }
        if (held == null) return run();
        try { return run(); }
        finally
        {
            foreach (var (r, state) in held)
            {
                active.Remove(r);
                r.RestoreCallerState(state);
            }
        }
    }

    internal static bool Custom(string type) =>
        type.EndsWith("__c", StringComparison.OrdinalIgnoreCase) && string.IsNullOrWhiteSpace(SchemaCatalog.GetCustomSettingsType(type));
}

internal static partial class FieldConstraints
{
    // Fields an insert fills in on the caller's behalf.
    internal static List<string> FilledOnInsert(SObject record)
    {
        List<string> names = null;
        foreach (var field in For(record) ?? Array.Empty<DescribeFieldResult>())
        {
            var meta = field.Metadata;
            if (meta.AutoNumber || !meta.IsNameField && (meta.DefaultValue != null || field.getDefaultValue() != null))
                if (!record.isSet(field.getName())) (names ??= new()).Add(field.getName());
        }
        return names;
    }
}

public partial class SObject
{
    internal sealed class CallerState
    {
        public List<string> Filled;
        public bool Activity, HadAccount;
        public object HeldAccount;
        public List<(string Relationship, string Field, SObject Parent, bool Assigned)> References;
    }

    internal CallerState HoldCallerState()
    {
        if (triggerReadOnly) return null;
        CallerState state = HoldActivity(null);
        if (Id == null && Wide16BDml.Custom(ApiName) && FieldConstraints.FilledOnInsert(this) is { } filled)
            state = new CallerState { Filled = filled };
        if (HasReferenceParents)
            foreach (var (rel, assigned) in (assignedParents ?? Enumerable.Empty<string>()).Select(n => (n, true))
                .Concat((putParents ?? Enumerable.Empty<string>()).Select(n => (n, false))))
            {
                if (!parents.TryGetValue(rel, out var parent) || parent == null || parent.Id != null) continue;
                var field = SoqlCompat.Relationship(ApiName, rel)?.getName();
                if (field == null || GetStoredField(field) != null) continue;
                ((state ??= new CallerState()).References ??= new()).Add((rel, field, parent, assigned));
            }
        return state;
    }

    internal void RestoreCallerState(CallerState state)
    {
        if (Id != null && ReferenceEquals(this, TriggerDispatcher.Find(Id))) return;
        RestoreActivity(state);
        if (state.Filled != null) foreach (var name in state.Filled) fields.Remove(name);
        if (state.References == null) return;
        foreach (var (rel, field, parent, assigned) in state.References)
        {
            if (parents.ContainsKey(rel) || GetStoredField(field) == null) continue;
            fields.Remove(field);
            parents[rel] = parent;
            if (assigned) (assignedParents ??= new HashSet<string>(StringComparer.OrdinalIgnoreCase)).Add(rel);
            else (putParents ??= new HashSet<string>(StringComparer.OrdinalIgnoreCase)).Add(rel);
        }
    }

    // Stored multi-select values follow the order of the picklist definition.
    internal void OrderMultiSelects(SObject record)
    {
        if (ReferenceEquals(this, record) || ApiName == null) return;
        List<(string, object)> changes = null;
        foreach (var pair in record.fields)
        {
            if (pair.Value is not string || !pair.Key.EndsWith("__c", StringComparison.OrdinalIgnoreCase)) continue;
            if (!fields.TryGetValue(pair.Key, out var v) || v is not string text || text.Length == 0) continue;
            var f = FormulaRuntime.FlowField(ApiName, pair.Key);
            if (f == null || f.getType() != DisplayType.MULTIPICKLIST || f.Metadata == null) continue;
            var declared = f.getPicklistValues().Select(e => e.getValue()).ToList();
            if (declared.Count == 0) continue;
            var parts = text.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(p => (Rank: declared.FindIndex(d => string.Equals(d, p, StringComparison.OrdinalIgnoreCase)), Text: p)).ToList();
            if (parts.Count == 0) continue;
            var ordered = string.Join(";", parts.OrderBy(p => p.Rank < 0 ? int.MaxValue : p.Rank).Select(p => p.Rank < 0 ? p.Text : declared[p.Rank]));
            if (ordered != text) (changes ??= new()).Add((pair.Key, ordered));
        }
        if (changes != null) foreach (var (k, v) in changes) fields[k] = v;
    }

    internal bool LiveFormulas;

    // Related rows of a query result are filled lazily.
    internal void KeepRelatedLive()
    {
        foreach (var p in parents.Values) if (p != null) { p.LiveFormulas = true; p.KeepRelatedLive(); }
        foreach (var list in children.Values) if (list != null) foreach (var c in list) if (c != null) { c.LiveFormulas = true; c.KeepRelatedLive(); }
    }

    [ThreadStatic] private static SObject reading;

    private object UserRead(string field)
    {
        if (Wide16BFormulas.Lazy || field == null || !field.EndsWith("__c", StringComparison.OrdinalIgnoreCase)) return get(field);
        var outer = reading;
        reading = this;
        try { return get(field); }
        finally { reading = outer; }
    }

    // Apex reads the formula value a record carries; only queries and recalculateFormulas fill it.
    private bool HeldFormula(string field, out object value)
    {
        value = null;
        if (Wide16BFormulas.Lazy || LiveFormulas || triggerReadOnly || SecurityRuntime.InEngine || CorpusApiRuntime.IsDeletedHandler == null
            || !field.EndsWith("__c", StringComparison.OrdinalIgnoreCase) || ApiName == null || ApiName.EndsWith("__mdt", StringComparison.OrdinalIgnoreCase)) return false;
        var describe = SoqlCompat.Field(ApiName, field);
        if (describe == null || !ReferenceEquals(reading, this) && !ReadByUser()) return false;
        if (selected != null && !selected.Contains(field)) throw new SObjectException($"SObject row was retrieved via SOQL without querying the requested field: {ApiName}.{describe.getName()}");
        if (fields.TryGetValue(field, out var held))
        {
            value = Coerce(field, held);
            if (value is Datetime stamp && QueriedFields != null) value = stamp.WholeSecond();
            return true;
        }
        if (selected != null) return false;
        if (QueriedFields != null || Id != null && ReferenceEquals(this, TriggerDispatcher.Find(Id))) return false;
        if (describe.getType() == DisplayType.BOOLEAN) value = false;
        return true;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool ReadByUser()
    {
        for (var skip = 1; skip < 14; skip++)
        {
            var method = new StackFrame(skip, false).GetMethod();
            if (method == null) return false;
            var type = method.DeclaringType;
            // Dynamic call sites run through generated frames.
            if (type == null || type.Assembly.IsDynamic || type.Namespace is "System.Dynamic" or "Microsoft.CSharp.RuntimeBinder") continue;
            if (typeof(SObject).IsAssignableFrom(type) || type.Name == "GeneratedFieldAccess") continue;
            return ExceptionOrigin.IsUser(type.Assembly) && type.Namespace != "Moxygen" && !type.Name.StartsWith("Moxygen");
        }
        return false;
    }
}

internal static class Wide16BFormulas
{
    internal static readonly bool Lazy = Environment.GetEnvironmentVariable("MOXYGEN_LAZY_FORMULAS") == "1";
}
