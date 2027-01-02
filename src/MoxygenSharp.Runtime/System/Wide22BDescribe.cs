using System.Globalization;

namespace Apex.System;

// Describe-only snapshot of further standard objects, taken from a default org. The engine keeps
// reading OrgACompat, so these values shape what Apex code sees without tightening DML or SOQL.
internal static class Wide22BDescribe
{
    private const int Mru = 1 << 8;
    internal const int Prefilter = 1 << 22, Distance = 1 << 23;

    internal sealed record Obj(OrgACompat.Obj Core, bool Mru, bool? RecordTypes, string Kind, string Parent);
    internal sealed record Extra(OrgACompat.Field Core, int Bits, string Label, int Length, int Digits, int Bytes, string Compound, string[] Refs, string[] Values, string[] Labels);
    internal sealed record Child(string Object, string Field, string Name, bool Cascade, bool Restrict, string[] Junctions, string[] JunctionTo);

    private sealed class Tables
    {
        public readonly Dictionary<string, Obj> Objects = new(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, Extra> Fields = new(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, global::System.Collections.Generic.List<Child>> Children = new(StringComparer.OrdinalIgnoreCase);
    }

    private static readonly Lazy<Tables> Data = new(Load);

    private static string OrNull(string s) => s.Length == 0 ? null : s;
    private static string[] Split(string s) => s.Length == 0 ? Array.Empty<string>() : s.Split(',');

    private static (string[], string[]) Choices(string s)
    {
        if (s.Length == 0) return (null, null);
        var items = s.Split('|');
        return (items.Select(i => i.Split('=', 2)[0]).ToArray(), items.Select(i => i.Split('=', 2)[^1]).ToArray());
    }

    private static Tables Load()
    {
        var t = new Tables();
        using var stream = typeof(Wide22BDescribe).Assembly.GetManifestResourceStream("Wide22BDescribe.tsv");
        if (stream == null) return t;
        using var reader = new global::System.IO.StreamReader(stream);
        static int Hex(string s) => int.Parse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        static int Int(string s) => s.Length == 0 ? 0 : int.Parse(s, CultureInfo.InvariantCulture);
        while (reader.ReadLine() is { } line)
        {
            var c = line.Split('\t');
            switch (c[0])
            {
                case "O":
                    var of = Hex(c[4]);
                    t.Objects[c[1]] = new Obj(new OrgACompat.Obj(c[2], c[3], (OrgACompat.O)(of & 0xff)), (of & Mru) != 0,
                        c[5].Length == 0 ? null : c[5] == "1", OrNull(c[6]), OrNull(c[7]));
                    break;
                case "X":
                    var (xv, xl) = Choices(c[6]);
                    t.Fields[c[1] + "." + c[2]] = new Extra(null, Hex(c[3]) << 22, null, 0, 0, 0, OrNull(c[4]), Split(c[5]), xv, xl);
                    break;
                case "C":
                    if (!t.Children.TryGetValue(c[1], out var kids)) t.Children[c[1]] = kids = new();
                    var cf = Hex(c[5]);
                    kids.Add(new Child(c[2], c[3], OrNull(c[4]), (cf & 1) != 0, (cf & 2) != 0, Split(c[6]), Split(c[7])));
                    break;
                case "F":
                    var bits = Hex(c[4]);
                    object dv = c[9] switch { "" => null, "b1" => true, "b0" => false, var s => s[1..] };
                    var (values, labels) = Choices(c[11]);
                    var core = new OrgACompat.Field(c[3], (OrgACompat.F)(bits & ((1 << 22) - 1)), Int(c[5]), Int(c[6]), dv,
                        c[10].Length > 0 ? Int(c[10]) : null, values, labels);
                    t.Fields[c[1] + "." + c[2]] = new Extra(core, bits, c[12], Int(c[8]), Int(c[7]), Int(c[14]), OrNull(c[13]), Split(c[15]), values, labels);
                    break;
            }
        }
        return t;
    }

    private static bool Plain(string o) => o != null && !o.Contains("__");

    internal static Obj Object(string o) => Plain(o) ? Data.Value.Objects.GetValueOrDefault(o) : null;
    internal static Extra Field(string o, string f) => Plain(o) && Plain(f) ? Data.Value.Fields.GetValueOrDefault(o + "." + f) : null;
    internal static IReadOnlyList<Child> Children(string o) => Plain(o) ? Data.Value.Children.GetValueOrDefault(o) : null;

    internal static Child FindChild(string parent, ChildRelationshipDef def)
    {
        var kids = Children(parent);
        if (kids == null) return null;
        Child hit = null;
        foreach (var k in kids)
        {
            if (!string.Equals(k.Object, def.ChildObject, StringComparison.OrdinalIgnoreCase) || !string.Equals(k.Field, def.FieldName, StringComparison.OrdinalIgnoreCase)) continue;
            if (string.Equals(k.Name, def.RelationshipName, StringComparison.OrdinalIgnoreCase)) return k;
            hit ??= k;
        }
        return hit;
    }

    internal static bool Allows(string o, OrgACompat.O flag) =>
        SecurityRuntime.InEngine || Object(o) is not { } known || OrgACompat.Object(o) != null ? Wide6ECompat.Allows(o, flag) : known.Core.Has(flag);

    internal static bool Flag(string o, OrgACompat.O flag) =>
        OrgACompat.Object(o)?.Has(flag) ?? Object(o)?.Core.Has(flag) ?? true;

    // Only Account, Contact, Lead and a few others can be merged.
    internal static bool Mergeable(string o) =>
        OrgACompat.Object(o)?.Has(OrgACompat.O.Mergeable)
        ?? Object(o)?.Core.Has(OrgACompat.O.Mergeable)
        ?? !(o != null && StandardCatalog.Contains(o));

    internal static bool Queryable(string o) =>
        SecurityRuntime.InEngine || OrgACompat.Object(o) != null || Object(o)?.Core.Has(OrgACompat.O.Queryable) != false;

    internal static IReadOnlyList<RecordTypeDef> RecordTypes(string o)
    {
        var all = RecordTypeCatalog.InfosFor(o);
        return all.Count == 1 && Object(o)?.RecordTypes == false ? Array.Empty<RecordTypeDef>() : all;
    }

    internal static FieldDef Picklist(FieldDef field)
    {
        if (field.Type is not (DisplayType.PICKLIST or DisplayType.COMBOBOX or DisplayType.MULTIPICKLIST) || !Plain(field.ObjectName) || !Plain(field.Name)) return field;
        var known = Field(field.ObjectName, field.Name);
        var listed = StandardCatalog.Get(field.ObjectName)?.Find(field.Name)?.Picklist;
        var fromCatalog = field.PicklistValues is not { Length: > 0 } || listed != null && field.PicklistValues.SequenceEqual(listed) && field.PicklistActive == null;
        if (field.PicklistValues is { Length: > 0 } && !(fromCatalog && known?.Values != null))
        {
            if (string.IsNullOrEmpty(field.PicklistDefault) && field.PicklistActive == null && OrgACompat.Find(field.ObjectName, field.Name)?.Default is string chosen)
                return field with { PicklistDefault = chosen };
            return field;
        }
        if (known?.Values == null || RecordTypeCatalog.HasCustomTypes(field.ObjectName)) return field;
        var activity = field.Name == "Type" && field.ObjectName is "Task" or "Event";
        if (!activity && listed is { Length: > 0 } && !listed.All(v => known.Values.Contains(v, StringComparer.OrdinalIgnoreCase))) return field;
        return field with { PicklistValues = known.Values, PicklistLabels = known.Labels, PicklistActive = null, PicklistDefault = field.PicklistDefault ?? known.Core?.Default as string };
    }

    // Targets a project uses, plus the queue behind an owner lookup.
    internal static List<SObjectType> References(string field, string[] refs, List<SObjectType> local)
    {
        if (refs is not { Length: > 1 } || local.Count == 0) return local;
        var names = new HashSet<string>(local.Select(t => t.ToString()), StringComparer.OrdinalIgnoreCase);
        var owner = field == "OwnerId" && refs.Length == 2;
        if (owner && !names.Contains("User")) return local;
        var merged = new global::System.Collections.Generic.List<SObjectType>(local);
        foreach (var r in refs)
        {
            if (names.Contains(r) || !(owner || SchemaCatalog.IsRegistered(r)) || Wide7BCompat.IsPhantom(r)) continue;
            if (SchemaCatalog.GetReferenced(r) is { } t) { merged.Add(t); names.Add(r); }
        }
        return merged.Count == local.Count ? local : new List<SObjectType>(merged.OrderBy(t => t.ToString(), StringComparer.Ordinal));
    }

    internal static List<ChildRelationship> WithChildren(SObjectType parent, List<ChildRelationship> local)
    {
        var all = new List<ChildRelationship>(local);
        if (Children(parent?.ToString()) is not { } kids) return all;
        var names = new HashSet<string>(local.Select(c => c.getRelationshipName()).Where(n => n != null), StringComparer.OrdinalIgnoreCase);
        foreach (var k in kids)
        {
            if (k.Name == null || names.Contains(k.Name) || !SchemaCatalog.IsRegistered(k.Object)) continue;
            var child = SchemaCatalog.GetType(k.Object);
            if (child?.getDescribe().fields.getMap().containsKey(k.Field) != true) continue;
            names.Add(k.Name);
            all.add(new ChildRelationship(new ChildRelationshipDef(k.Name, child.ToString(), k.Field), parent));
        }
        return all;
    }

    internal static Dictionary<string, object> Shape(params (string Key, object Value)[] pairs) => pairs.ToDictionary(p => p.Key, p => p.Value);

    internal static bool SameKind(DisplayType local, string org)
    {
        static int Kind(string t) => t switch
        {
            "string" or "textarea" or "picklist" or "multipicklist" or "combobox" or "phone" or "email" or "url" or "encryptedstring" => 1,
            "int" or "integer" or "long" or "double" or "currency" or "percent" => 2,
            "id" or "reference" => 3,
            "date" or "datetime" => 4,
            _ => 0
        };
        var mine = local.ToString().ToLowerInvariant();
        return mine == org || Kind(mine) != 0 && Kind(mine) == Kind(org);
    }
}

public partial class DescribeFieldResult
{
    private Wide22BDescribe.Extra extra;
    private bool extraLoaded;

    private Wide22BDescribe.Extra Extra
    {
        get
        {
            if (!extraLoaded)
            {
                extra = Metadata == null && AddressKind == 0 ? Wide22BDescribe.Field(objectType?.ToString(), @field.Name) : null;
                extraLoaded = true;
            }
            return extra;
        }
    }

    private Wide22BDescribe.Extra Sized => Extra is { Core: not null } e && Wide22BDescribe.SameKind(@field.Type, e.Core.Type) ? e : null;

    public bool isQueryByDistance() => IsGeo || Extra is { } e && (e.Bits & Wide22BDescribe.Distance) != 0;
    public bool isDisplayLocationInDecimal() => false;
    public bool? getDataTranslationEnabled() => null;
    public string getMask() => null;
    public string getMaskType() => null;
    public FilteredLookupInfo getFilteredLookupInfo() => null;

    public List<SObjectType> UserReferenceTo() => Wide22BDescribe.References(@field.Name, Extra?.Refs, getReferenceTo());
}

public class FilteredLookupInfo
{
    public List<string> getControllingFields() => new();
    public bool isDependent() => false;
    public bool isOptionalFilter() => false;
}

public partial class DescribeSObjectResult
{
    private bool full;

    internal DescribeSObjectResult With(SObjectDescribeOptions options)
    {
        if (options != SObjectDescribeOptions.FULL) return this;
        var copy = (DescribeSObjectResult)MemberwiseClone();
        copy.full = true;
        return copy;
    }

    public List<ChildRelationship> UserChildRelationships() => customFlag ? getChildRelationships() : Wide22BDescribe.WithChildren(token, children);

    public bool getIsInterface() => false;
    public bool getIsSubtype() => isSubtype();
    public bool? getDataTranslationEnabled() => null;
    public string getDefaultImplementation() => null;
    public string getImplementedBy() => null;
    public string getImplementsInterfaces() => null;
    public SObjectDescribeOptions getSObjectDescribeOption() => full ? SObjectDescribeOptions.FULL : SObjectDescribeOptions.DEFERRED;

    private (string Kind, string Parent)? KnownAssociate() =>
        !customFlag && Wide22BDescribe.Object(objectName) is { } o ? (o.Kind == null ? null : (o.Kind, o.Parent)) : Associate();
}

public partial class ChildRelationship
{
    private Wide22BDescribe.Child Known => Wide22BDescribe.FindChild(owner, def);

    internal object Json() => Wide22BDescribe.Shape(("cascadeDelete", isCascadeDelete()), ("childSObject", def.ChildObject), ("deprecatedAndHidden", false),
        ("field", def.FieldName), ("junctionIdListNames", getJunctionIdListNames().Cast<object>().ToList()),
        ("junctionReferenceTo", getJunctionReferenceTo().Select(t => (object)t.ToString()).ToList()),
        ("relationshipName", getRelationshipName()), ("restrictedDelete", isRestrictedDelete()));

    public List<string> getJunctionIdListNames() => new(Known?.Junctions ?? Array.Empty<string>());
    public List<SObjectType> getJunctionReferenceTo() => new((Known?.JunctionTo ?? Array.Empty<string>()).Where(SchemaCatalog.Contains).Select(SchemaCatalog.GetType));
}

public partial class Map<TKey, TValue>
{
    internal bool GlobalDescribe;

    // Standard objects the project never names are loaded when code looks them up by name.
    private bool Resolves(TKey key)
    {
        if (!GlobalDescribe || Count == 0 || key is not string name || this is not Map<string, SObjectType> map) return false;
        if (SchemaCatalog.LookUpStandard(name) is not { } type) return false;
        map[type.ToString().ToLowerInvariant()] = type;
        return true;
    }
}

public static partial class SchemaCatalog
{
    internal static SObjectType LookUpStandard(string name)
    {
        if (string.IsNullOrEmpty(name) || Wide22BDescribe.Object(name) == null || Wide7BCompat.IsPhantom(name)) return null;
        return Materialize(name, true) ? Types[name] : null;
    }
}

public partial class SObjectType
{
    public List<ChildRelationship> UserChildRelationships() => describe.UserChildRelationships();
}

public partial class RecordTypeInfo
{
    internal object Json() => Wide22BDescribe.Shape(("active", isActive()), ("available", isAvailable()), ("defaultRecordTypeMapping", isDefaultRecordTypeMapping()),
        ("developerName", getDeveloperName()), ("master", isMaster()), ("name", getName()), ("recordTypeId", getRecordTypeId()?.ToString()),
        ("urls", Wide22BDescribe.Shape(("layout", "/services/data/v68.0/sobjects/" + info.ObjectName + "/describe/layouts/" + getRecordTypeId()))));
}

public partial class Schema
{
    public partial class PicklistEntry
    {
        internal object Json() => Wide22BDescribe.Shape(("active", active), ("defaultValue", defaultValue), ("label", label), ("validFor", validFor), ("value", value));
    }
}
