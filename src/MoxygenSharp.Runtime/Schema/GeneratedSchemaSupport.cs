using System.Globalization;

namespace Apex.System;

public static partial class SchemaCatalog
{
    private static HashSet<string> generatedFields;

    // Merge scans skip generated lookups that no stored record uses.
    internal static bool SkipGeneratedMergeScan(string objectName, string fieldName, ID duplicateId)
    {
        if (generatedFields == null || !generatedFields.Contains(objectName + "." + fieldName)) return false;
        return fieldName == "MasterRecordId" || !CorpusApiRuntime.All(objectName).Any(r => DataCompatRuntime.AsId(r.GetStoredField(fieldName)) == duplicateId);
    }

    private static void Track(IEnumerable<FieldDef> fields)
    {
        generatedFields ??= new(StringComparer.OrdinalIgnoreCase);
        foreach (var f in fields) if (f.Type == DisplayType.REFERENCE) generatedFields.Add(f.ObjectName + "." + f.Name);
    }

    private static Dictionary<string, global::System.Collections.Generic.List<string>> sharedPrefixes;

    public static Func<string, ID, bool> StoredInHandler { get; set; }

    private static void AddGenerated(string name, string prefix, bool owned, Func<SObject> factory, params FieldDef[] fields)
    {
        Factories[name] = factory;
        var all = CommonFields(name).Where(f => f.Name != "RecordTypeId" && (owned || f.Name != "OwnerId")).Concat(fields.Select(Standard)).ToArray();
        Track(all);
        RegisterShared(name, string.IsNullOrEmpty(prefix) ? "000" : prefix, all);
    }

    private static void RegisterShared(string name, string prefix, FieldDef[] fields)
    {
        if (!PrefixToName.TryGetValue(prefix, out var first))
        {
            RegisterStandard(name, prefix, fields, Array.Empty<ChildRelationshipDef>());
            return;
        }

        Types[name] = new SObjectType(name, prefix, fields, Array.Empty<ChildRelationshipDef>(), false);
        sharedPrefixes ??= new(StringComparer.Ordinal);
        if (!sharedPrefixes.TryGetValue(prefix, out var list)) sharedPrefixes[prefix] = list = new() { first };
        list.Add(name);
    }

    // History and status objects share a key prefix, so the store decides which one owns an id.
    private static string SharedOwner(string prefix, string first, ID id)
    {
        if (sharedPrefixes == null || StoredInHandler == null || !sharedPrefixes.TryGetValue(prefix, out var list)) return first;
        foreach (var name in list)
        {
            if (StoredInHandler(name, id)) return name;
        }

        return first;
    }

    // Standard fields the platform derives and reports as not createable.
    private static readonly HashSet<string> ReadOnlyStandard = new(StringComparer.OrdinalIgnoreCase)
    {
        "Case.ContactEmail", "Case.ContactFax", "Case.ContactMobile", "Case.ContactPhone", "Case.IsClosed",
        "Case.IsClosedOnCreate", "Case.MasterRecordId", "Case.LastReferencedDate", "Case.LastViewedDate",
        "WorkOrder.GrandTotal", "WorkOrder.ServiceAppointmentCount", "WorkOrder.DurationInMinutes"
    };

    private static FieldDef Standard(FieldDef f)
    {
        if (ReadOnlyStandard.Contains(f.ObjectName + "." + f.Name)) return f with { Createable = false, Updateable = false };
        if (f.ObjectName == "WorkOrder" && f.Name is "LineItemCount" or "Subtotal" or "TotalPrice")
            return f with { SummaryOperation = f.Name == "LineItemCount" ? "count" : "sum", SummaryForeignKey = "WorkOrderLineItem.WorkOrderId", SummarizedField = f.Name == "LineItemCount" ? null : "WorkOrderLineItem." + f.Name };
        return f;
    }

    private static void ExtendGenerated(string name, params FieldDef[] fields)
    {
        fields = fields.Select(Standard).ToArray();
        if (!Types.TryGetValue(name, out var type)) return;
        var map = type.getDescribe().fields.getMap();
        foreach (var field in fields)
        {
            if (!map.containsKey(field.Name)) Track(new[] { field });
            if (!map.containsKey(field.Name)) map.put(field.Name, new SObjectField(new DescribeFieldResult(field, type)));
        }
    }

    private static void AddChangeEvent(string source, Func<SObject> factory)
    {
        var name = source + "ChangeEvent";
        Factories[name] = factory;
        var fields = Types[source].getDescribe().fields.getMap().Values.Select(f => f.getDescribe().Definition with { ObjectName = name, Nillable = true })
            .Concat(new[] { Field(name, "ReplayId", DisplayType.STRING), Field(name, "ChangeEventHeader", DisplayType.COMPLEXVALUE) }).ToArray();
        Track(fields);
        RegisterShared(name, "000", fields);
    }

    private static void LinkGenerated(string parent, string relationship, string child, string field)
    {
        if (Types.TryGetValue(parent, out var type) && Types.ContainsKey(child))
        {
            type.getDescribe().AddChildRelationship(new ChildRelationshipDef(relationship, child, field));
        }
    }

    // Compound address fields exist wherever their components do.
    private static void AddCompoundAddresses()
    {
        foreach (var type in Types.Values.ToArray())
        {
            var d = type.getDescribe();
            var map = d.fields.getMap();
            foreach (var pre in new[] { "", "Billing", "Shipping", "Mailing", "Other" })
                if (map.containsKey(pre + "Street") && map.containsKey(pre + "City"))
                    ExtendGenerated(d.getName(), Field(d.getName(), pre + "Address", DisplayType.ADDRESS));
        }
    }

    internal static IEnumerable<SObjectType> AllTypes() => Dormant.Count == 0 ? Types.Values.ToArray() : Types.Where(p => !Dormant.Contains(p.Key)).Select(p => p.Value).ToArray();
}

public partial class DescribeFieldResult
{
    internal FieldDef Definition => @field;
}

public partial class SObject
{
    // Loosely typed parents, such as custom metadata relationships to EntityDefinition and FieldDefinition.
    public string QualifiedApiName { get => TextField("QualifiedApiName"); set => put("QualifiedApiName", value); }
    public SObject SetupOwner => getSObject("SetupOwner");
}

public static class GeneratedFieldAccess
{
    public static bool? Flag(object v) => v switch
    {
        null => null,
        bool b => b,
        string s => bool.TryParse(s, out var b) ? b : null,
        _ => Convert.ToBoolean(v)
    };

    public static decimal? Number(object v) => v switch
    {
        null => null,
        decimal d => d,
        string s => decimal.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out var d) ? d : null,
        _ => Convert.ToDecimal(v, CultureInfo.InvariantCulture)
    };

    public static int? Int(object v) => v is int i ? i : Number(v) is { } d ? (int)d : null;
    public static long? Long(object v) => v is long l ? l : Number(v) is { } d ? (long)d : null;
    public static string Text(object v) => v == null ? null : v as string ?? Convert.ToString(v, CultureInfo.InvariantCulture);
    public static ID Ref(object v) => DataCompatRuntime.AsId(v);

    public static Date Day(object v) => v switch
    {
        Date d => d,
        Datetime t => t.dateGmt(),
        string s when s.Length >= 10 => Date.valueOf(s.Substring(0, 10)),
        _ => null
    };

    public static Datetime Stamp(object v) => v switch
    {
        Datetime t => t,
        Date d => d.toDatetime(),
        string s when s.Length > 0 => Datetime.valueOf(s),
        _ => null
    };

    public static List<string> Strings(object v) => v switch
    {
        null => null,
        List<string> l => l,
        IEnumerable e and not string => new List<string>(e.Cast<object>().Select(x => Convert.ToString(x))),
        _ => new List<string> { Convert.ToString(v) }
    };

    public static T Parent<T>(SObject record, string relationship) where T : SObject
    {
        SObject parent;
        record.CheckParentSelected(relationship);
        try { parent = record.getSObject(relationship); }
        catch (global::System.Exception) when (record.GetParents().All(p => !string.Equals(p.Key, relationship, StringComparison.OrdinalIgnoreCase))) { return null; }
        if (parent == null || parent is T) return (T)parent;
        var typed = (T)Activator.CreateInstance(typeof(T));
        foreach (var pair in parent.getPopulatedFieldsAsMap()) typed.put(pair.Key, pair.Value);
        foreach (var pair in parent.GetParents()) typed.putSObject(pair.Key, pair.Value);
        typed.CopyRelated(parent);
        return typed;
    }
}
