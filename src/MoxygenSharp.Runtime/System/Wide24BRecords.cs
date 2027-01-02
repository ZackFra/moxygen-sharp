using System.Runtime.CompilerServices;

namespace Apex.System;

// SObject instance methods as user Apex sees them.
public partial class SObject
{
    private ID w24bCloneSource;

    private static NullPointerException W24BNoName() => new("Argument cannot be null.");

    private static string W24BLocal(string name) => ProjectNamespace.Prefix != null ? ProjectNamespace.Local(name) : name;

    private static bool W24BStandard(string type) => StrictObject(type) || type is "Task" or "Event" or "User" or "Campaign";

    private bool W24BChecks => !W23BLenientFields && !SecurityRuntime.InEngine && NamedType == null && ApiName != null;

    private bool W24BGoverned => W24BChecks && (W24BStandard(ApiName) || Wide16CDescribe.IsDeclared(ApiName));

    // ---------- get and put ----------

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void W24BCheckBlankGet(string name)
    {
        if (name is { Length: > 0 } || !W24BGoverned || !CalledByUser()) return;
        if (name == null) throw W24BNoName();
        throw new SObjectException($"Invalid field  for {ApiName}");
    }

    private static readonly HashSet<string> W24BAudit = new(StringComparer.OrdinalIgnoreCase)
        { "CreatedDate", "CreatedById", "LastModifiedDate", "LastModifiedById", "SystemModstamp" };

    private static readonly HashSet<string> W24BDerived = new(StringComparer.OrdinalIgnoreCase)
        { "Account.JigsawCompanyId", "Task.IsClosed", "Task.IsArchived", "Event.IsArchived" };

    private object W24BPut(string name, object value)
    {
        if (name == null) throw W24BNoName();
        if (!W24BGoverned) return value;
        var local = W24BLocal(name);
        if (name.Length == 0) throw new SObjectException($"Invalid field  for {ApiName}");
        if (!local.Contains("__"))
        {
            if (SoqlCompat.Same(local, "Name") && ApiName is "Contact" or "Lead" or "User") throw new SObjectException($"Invalid field {name} for {ApiName}");
            if (W24BStandard(ApiName) && ApiName != "User")
            {
                if (W24BAudit.Contains(local) || W24BDerived.Contains(ApiName + "." + local)) throw new SObjectException($"Field {name} is not editable");
                if (W24BNotAField(local)) throw new SObjectException($"Invalid field {name} for {ApiName}");
            }
        }
        else if (local.EndsWith("__r", StringComparison.OrdinalIgnoreCase) && SoqlCompat.Field(ApiName, local) == null
            && (SoqlCompat.Relationship(ApiName, local) != null || SoqlCompat.Child(ApiName, local) != null))
            throw new SObjectException($"Invalid field {name} for {ApiName}");

        var raw = ApexBoxing.Unbox(value);
        if (raw is int or long && PutTarget(ApiName, local) == "Decimal") return Convert.ToDecimal(raw);
        return value;
    }

    // Addresses and relationships cannot be written through put().
    private bool W24BNotAField(string name)
    {
        var field = SoqlCompat.Field(ApiName, name);
        if (field != null) return field.getType() == DisplayType.ADDRESS;
        return SoqlCompat.Relationship(ApiName, name) != null || SoqlCompat.Child(ApiName, name) != null;
    }

    private string W24BCanonical(string name)
    {
        if (name == null || !W24BGoverned || fields.ContainsKey(name)) return name;
        var local = W24BLocal(name);
        return SoqlCompat.Field(ApiName, local)?.getName() is { } shown && string.Equals(shown, local, StringComparison.OrdinalIgnoreCase) ? shown : name;
    }

    // ---------- isSet ----------

    private bool W24BUnknownSet(string name)
    {
        if (name == null) { if (W24BGoverned) throw W24BNoName(); return false; }
        if (!W24BGoverned || fields.ContainsKey(name) || stripped != null) return false;
        var local = W24BLocal(name);
        if (local.Length > 0 && !local.Contains('.'))
        {
            if (SoqlCompat.Field(ApiName, local) != null || KnownFor() is not { } known) return false;
            if (local.EndsWith("Address", StringComparison.OrdinalIgnoreCase) || local.EndsWith("__s", StringComparison.OrdinalIgnoreCase)) return false;
            if (known.Fields.Contains(local) && SoqlCompat.Relationship(ApiName, local) == null) return false;
            // Custom objects accept the standard names they may carry.
            if (!W24BStandard(ApiName) && !local.Contains("__")) return false;
        }
        throw new SObjectException("Invalid field: " + name);
    }

    // ---------- clear ----------

    public void W24BClear()
    {
        clear();
        parents.Clear();
        foreach (var key in children.Keys.ToArray()) children[key] = new List<SObject>();
        clearedParents = null;
        assignedParents = null;
        putParents = null;
    }

    // ---------- relationships ----------

    // The relationship behind a name, or null when the schema cannot settle it.
    private DescribeFieldResult W24BLink(string name)
    {
        if (name == null) throw W24BNoName();
        if (!W24BGoverned || name.Contains('.')) return null;
        var local = W24BLocal(name);
        if (SoqlCompat.Relationship(ApiName, local) is { } link) return link;
        if (parents.ContainsKey(local) || SoqlCompat.Same(local, "UserRecordAccess")) return null;
        var field = SoqlCompat.Field(ApiName, local);
        var refused = field != null
            ? (field.getType() != DisplayType.REFERENCE || !string.IsNullOrEmpty(field.getRelationshipName())) && (W24BStandard(ApiName) || field.HasDeclaredType)
            : W24BStandard(ApiName) && (children.ContainsKey(local) || SoqlCompat.Child(ApiName, local) != null);
        if (refused) throw new SObjectException($"Invalid relationship {name} for {ApiName}");
        return null;
    }

    private string W24BTokenLink(SObjectField token)
    {
        if (token == null) throw W24BNoName();
        var d = token.getDescribe();
        var rel = d.getRelationshipName();
        var owner = d.getSObjectType()?.ToString();
        if (owner == null || !W24BGoverned || !(W24BStandard(owner) || Wide16CDescribe.IsDeclared(owner))) return rel;
        if (string.IsNullOrEmpty(rel))
        {
            if (d.getType() != DisplayType.REFERENCE) throw new SObjectException($"{owner}.{d.getName()} is not a relationship");
            return rel;
        }
        if (!SoqlCompat.Same(owner, ApiName) && !(owner == "Activity" && ApiName is "Task" or "Event"))
            throw new SObjectException($"{owner}.{rel} does not belong to SObject type {ApiName}");
        return rel;
    }

    public SObject W24BGetSObject(string name) { W24BLink(name); return getSObject(name); }

    public SObject W24BGetSObject(SObjectField token) => getSObject(W24BTokenLink(token));

    public SObject putSObject(string relationshipName, SObject value)
    {
        parents.TryGetValue(relationshipName, out var previous);
        parents[relationshipName] = value;
        NotePutParent(relationshipName, value);
        return previous;
    }

    public SObject putSObject(SObjectField field, SObject value) => putSObject(field.getDescribe().getRelationshipName(), value);

    public SObject W24BPutSObject(string name, SObject value)
    {
        var link = W24BLink(name);
        if (link == null)
        {
            if (W24BGoverned && !parents.ContainsKey(name)) RequireKnownParent(W24BLocal(name));
            return putSObject(name, value);
        }
        if (value != null && !W24BFits(link, value)) throw new SObjectException($"Illegal assignment from {value.ApiName} to {ApiName}");
        return putSObject(link.getRelationshipName(), value);
    }

    public SObject W24BPutSObject(SObjectField token, SObject value) => W24BPutSObject(W24BTokenLink(token), value);

    private bool W24BFits(DescribeFieldResult link, SObject value)
    {
        var given = value.NamedType ?? value.ApiName;
        if (given == null || given is "SObject" or "Name" || !W24BStandard(ApiName) && !link.HasDeclaredType) return true;
        var targets = link.getReferenceTo();
        if (targets == null || targets.Count == 0) return true;
        if (targets.Any(t => SoqlCompat.Same(t.ToString(), given))) return true;
        var rel = link.getRelationshipName();
        if (rel == "Owner") return given is not ("Account" or "Contact" or "Opportunity" or "Lead" or "Case") && (targets.Count > 1 || given != "Group");
        if (rel == "Who") return given is not ("Account" or "Opportunity" or "Case" or "User");
        if (targets.Count > 1) return !(rel == "What" && given is "Contact" or "Lead");
        var only = targets[0].ToString();
        return !(W24BStandard(only) || Wide16CDescribe.IsDeclared(only)) || !(W24BStandard(given) || Wide16CDescribe.IsDeclared(given));
    }

    private void W24BCheckChildren(string name)
    {
        if (name == null) throw W24BNoName();
        if (!W24BGoverned || children.ContainsKey(name) || stripped != null) return;
        var local = W24BLocal(name);
        if (SoqlCompat.Child(ApiName, local) != null) return;
        var field = SoqlCompat.Field(ApiName, local);
        if (field != null ? W24BStandard(ApiName) || field.HasDeclaredType : W24BStandard(ApiName) && SoqlCompat.Relationship(ApiName, local) != null)
            throw new SObjectException($"Invalid aggregate relationship {name} for {ApiName}");
    }

    // ---------- clone ----------

    public ID getCloneSourceId() => w24bCloneSource;

    // Only a copy that drops the Id of a saved record counts as a clone.
    private void W24BMarkClone(SObject from, bool preserveId)
    {
        ID source = null;
        if (from.fields.TryGetValue("Id", out var held) && held != null)
        {
            try { source = DataCompatRuntime.AsId(held); } catch (global::System.Exception) { }
        }
        w24bCloneSource = preserveId ? from.w24bCloneSource : source ?? from.w24bCloneSource;
        cloned = w24bCloneSource != null;
    }

    private static bool W24BDropsNumber(string type, string field) =>
        OrgACompat.Find(type, field) is { } f && f.Has(OrgACompat.F.AutoNumber);
}

public static partial class Formula
{
    // The platform answers with an empty list when the object has no formulas.
    internal static bool W24BNothingToRecalculate(IEnumerable<SObject> records)
    {
        if (records == null) throw new NullPointerException("Expected a non-null list of SObjects");
        string type = null;
        foreach (var record in records)
        {
            if (record == null) throw new IllegalArgumentException("Cannot recalculate formulas with null in set of entities");
            type ??= record.ApiName;
            if (!SoqlCompat.Same(type, record.ApiName)) throw new IllegalArgumentException("Cannot recalculate formulas on a mixed set of entities");
        }
        return type != null && FormulaRuntime.W24BHasNoFormulas(type);
    }
}

public static partial class FormulaRuntime
{
    internal static bool W24BHasNoFormulas(string type)
    {
        if (type.Contains("__") || OrgACompat.Object(type) == null || SoqlCompat.FieldsOf(type) is not { } fields) return false;
        foreach (var token in fields.Values)
        {
            var d = token.getDescribe();
            if (d.isCalculated() && d.getName().Contains("__")) return false;
        }
        return true;
    }
}

public partial class Map<TKey, TValue>
{
    // The key set of a populated-fields map still lets keys go.
    internal bool W24BPopulated;

    internal Map<TKey, TValue> W24BFreeze() { Frozen = W24BPopulated = true; return this; }

    private void W24BDropKey(TKey key)
    {
        if (!W24BPopulated) { remove(key); return; }
        Frozen = false;
        try { remove(key); } finally { Frozen = true; }
    }

    private void W24BDropKeys()
    {
        if (!W24BPopulated) { clear(); return; }
        Frozen = false;
        try { clear(); } finally { Frozen = true; }
    }
}
