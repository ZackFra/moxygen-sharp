namespace Apex.System;

// Describe flags, defaults and picklists of common standard objects as a default org reports them.
internal static partial class OrgACompat
{
    [Flags]
    internal enum F
    {
        Nillable = 1 << 0, Createable = 1 << 1, Updateable = 1 << 2, Filterable = 1 << 3, Groupable = 1 << 4, Sortable = 1 << 5,
        Aggregatable = 1 << 6, AutoNumber = 1 << 7, Unique = 1 << 8, CaseSensitive = 1 << 9, IdLookup = 1 << 10, RestrictedPicklist = 1 << 11,
        DefaultedOnCreate = 1 << 12, HtmlFormatted = 1 << 13, CascadeDelete = 1 << 14, RestrictedDelete = 1 << 15, NamePointing = 1 << 16,
        Permissionable = 1 << 17, NameField = 1 << 18, Calculated = 1 << 19, WriteRequiresMasterRead = 1 << 20, ExternalId = 1 << 21
    }

    [Flags]
    internal enum O
    {
        Createable = 1 << 0, Updateable = 1 << 1, Deletable = 1 << 2, Searchable = 1 << 3, Mergeable = 1 << 4, Undeletable = 1 << 5, FeedEnabled = 1 << 6, Queryable = 1 << 7
    }

    internal sealed record Field(string Type, F Flags, int Precision, int Scale, object Default, int? Order, string[] Values, string[] Labels)
    {
        public bool Has(F f) => (Flags & f) != 0;
    }

    internal sealed record Obj(string Label, string Plural, O Flags)
    {
        public bool Has(O f) => (Flags & f) != 0;
    }

    private sealed class Tables
    {
        public readonly Dictionary<string, Field> Fields = new(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, Obj> Objects = new(StringComparer.OrdinalIgnoreCase);
    }

    private static readonly Lazy<Tables> Data = new(Load);

    private static Tables Load()
    {
        var t = new Tables();
        using var stream = typeof(OrgACompat).Assembly.GetManifestResourceStream("OrgDescribe.tsv");
        if (stream == null) return t;
        using var reader = new global::System.IO.StreamReader(stream);
        var hex = global::System.Globalization.NumberStyles.HexNumber;
        while (reader.ReadLine() is { } line)
        {
            var c = line.Split('\t');
            if (c[0] == "O") { t.Objects[c[1]] = new Obj(c[2], c[3], (O)int.Parse(c[4], hex)); continue; }
            object dv = c[9] switch { "" => null, "b1" => true, "b0" => false, var s => s[1..] };
            string[] values = null, labels = null;
            if (c[11].Length > 0)
            {
                var items = c[11].Split('|');
                values = items.Select(i => i.Split('=', 2)[0]).ToArray();
                labels = items.Select(i => i.Split('=', 2)[^1]).ToArray();
            }
            t.Fields[c[1] + "." + c[2]] = new Field(c[3], (F)int.Parse(c[4], hex), int.Parse(c[5]), int.Parse(c[6]), dv, c[10].Length > 0 ? int.Parse(c[10]) : null, values, labels);
        }
        return t;
    }

    internal static Field Find(string o, string f) =>
        o == null || f == null || o.Contains("__") || f.Contains("__") ? null : Data.Value.Fields.GetValueOrDefault(o + "." + f);

    internal static Obj Object(string o) => o == null || o.Contains("__") ? null : Data.Value.Objects.GetValueOrDefault(o);

    internal static bool Allows(string o, O flag) => Object(o)?.Has(flag) ?? true;

    // Fills picklists the local catalog leaves empty and replaces the abbreviated Industry list.
    internal static FieldDef Picklist(FieldDef field)
    {
        if (field.Type is not (DisplayType.PICKLIST or DisplayType.COMBOBOX) && !(field.Name == "Subject" && field.ObjectName is "Task" or "Event")) return field;
        var abbreviated = field.ObjectName == "Account" && field.Name == "Industry" && field.PicklistValues is ["Agriculture", "Tech", "Finance"];
        if (field.PicklistValues is { Length: > 0 } && !abbreviated) return field;
        if (Find(field.ObjectName, field.Name) is not { Values: not null } known) return field;
        var (values, labels) = (known.Values, known.Labels);
        // Values a project's record types assign belong to its picklist.
        if (RecordTypeCatalog.HasCustomTypes(field.ObjectName))
        {
            var extra = RecordTypeCatalog.InfosFor(field.ObjectName).Select(t => RecordTypeCatalog.PicklistFor(t, field.Name))
                .Where(p => p?.Values != null).SelectMany(p => p.Values).Select(v => v.Value)
                .Where(v => !string.IsNullOrEmpty(v) && !known.Values.Contains(v, StringComparer.OrdinalIgnoreCase)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            if (extra.Length > 0) (values, labels) = (values.Concat(extra).ToArray(), labels.Concat(extra).ToArray());
        }
        return field with { PicklistValues = values, PicklistLabels = labels, PicklistActive = null, PicklistDefault = field.PicklistDefault ?? known.Default as string };
    }

    // Groups sorted by a standard picklist in descending order put the null group last.
    internal static bool NullsLastDescending(DescribeFieldResult f) => f != null && f.getType() == DisplayType.PICKLIST && !f.isCustom();

    // SUM and AVG results are doubles in Apex, so whole values print with one decimal place.
    internal static object Aggregate(object v) => v is decimal d && d.Scale == 0 ? d + 0.0m : v;
}

public partial class DescribeFieldResult
{
    private OrgACompat.Field org;
    private bool orgLoaded;

    private OrgACompat.Field Org
    {
        get
        {
            if (!orgLoaded)
            {
                org = Metadata == null && AddressKind == 0 ? OrgACompat.Find(objectType?.ToString(), @field.Name) ?? Sized?.Core : null;
                orgLoaded = true;
            }
            return org;
        }
    }

    // Checkboxes on these objects that the snapshot leaves out follow the same rule as the rest.
    private bool UnlistedFlag => Org == null && @field.Type == DisplayType.BOOLEAN && Metadata == null && !isCustom() && !isCalculated() && OrgACompat.Object(objectType?.ToString()) != null;

    public bool EngineisNillable() => InternalNillable;
    public bool EngineisCreateable() => SchemaCreateable && !IsSystemManaged && SecurityRuntime.CanField(this, AccessOp.Create);
    public bool EngineisUpdateable() => SchemaUpdateable && !IsSystemManaged && SecurityRuntime.CanField(this, AccessOp.Edit);
    public bool EngineisGroupable() => field.Type is not (DisplayType.TEXTAREA or DisplayType.BASE64 or DisplayType.DATETIME or DisplayType.MULTIPICKLIST or DisplayType.ENCRYPTEDSTRING);
    internal bool InternalNillable => Metadata == null || Metadata.IsNameField ? @field.Nillable && !StandardDescribe.Required(objectType?.ToString(), @field.Name) : isNillable();
    internal bool InternalCascade => @field.MasterDetail || string.Equals(Metadata?.DeleteConstraint, "Cascade", StringComparison.OrdinalIgnoreCase);
    internal int InternalPrecision => Metadata == null ? 18 : getPrecision();
    internal int InternalScale => @field.Scale == 0 && @field.Type == DisplayType.CURRENCY && !isCalculated() && Metadata == null && objectType?.ToString() is { } owner && !owner.Contains("__") && !@field.Name.Contains("__") ? Standard?.Scale ?? 2 : @field.Scale;
}

public partial class DescribeSObjectResult
{
    private OrgACompat.Obj Org => customFlag ? null : OrgACompat.Object(objectName) ?? Wide22BDescribe.Object(objectName)?.Core;
}

public partial class SObject
{
    // Apex returns null from getSObjects when a subquery matched no rows.
    public List<SObject> UserSObjects(string relationshipName) { W24BCheckChildren(relationshipName); CheckChildSelected(relationshipName); return getSObjects(relationshipName) is { Count: > 0 } rows ? rows : null; }
}
