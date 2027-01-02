namespace Apex.System;

// Registers objects from the built-in catalog the first time they are looked up.
public static partial class SchemaCatalog
{
    private static readonly object LazyGate = new();
    // Objects reached only through a lookup or child relationship stay out of enumerations.
    private static readonly HashSet<string> Dormant = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, string> Aliases = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, StandardCatalog.Entry> ProjectEntries = new(StringComparer.OrdinalIgnoreCase);

    private static StandardCatalog.Entry CatalogEntry(string name)
    {
        if (string.IsNullOrEmpty(name) || name.Contains("__")) return ProjectEntries.GetValueOrDefault(name ?? "");
        if (ProjectEntries.TryGetValue(name, out var own)) return own;
        return StandardCatalog.Get(name) ?? StandardCatalog.Associated(name, parent =>
            StandardCatalog.Get(parent) ?? (Types.TryGetValue(parent, out var t) && !t.isCustom() ? new StandardCatalog.Entry { Name = t.ToString() } : null));
    }

    internal static bool IsRegistered(string name) => (name = ProjectNamespace.Local(name)) != null && !string.IsNullOrWhiteSpace(name) && Types.ContainsKey(name) && !Dormant.Contains(name);

    private static bool Materialize(string name, bool dormant = false)
    {
        if (string.IsNullOrEmpty(name)) return false;
        if (Types.ContainsKey(name))
        {
            if (!dormant && Dormant.Count > 0) Wake(name);
            return true;
        }
        if (name.Length < 3 || !char.IsLetter(name[0])) return false;
        lock (LazyGate)
        {
            if (Types.ContainsKey(name)) return true;
            var entry = CatalogEntry(name);
            if (entry == null) return false;
            var n = entry.Name;
            var fields = CommonFields(n).Where(f => (f.Name != "OwnerId" || entry.Has('o')) && (f.Name != "RecordTypeId" || entry.Has('r'))).ToList();
            if (entry.Has('e'))
            {
                fields.Add(Field(n, "ReplayId", DisplayType.STRING));
                fields.Add(Field(n, "EventUuid", DisplayType.STRING));
            }
            var seen = new HashSet<string>(fields.Select(f => f.Name), StringComparer.OrdinalIgnoreCase);
            foreach (var f in entry.Fields) if (seen.Add(f.Name)) fields.Add(ToDef(n, f));
            var all = fields.ToArray();
            Track(all);
            Factories.TryAdd(n, () => new SObject(n));
            var prefix = string.IsNullOrEmpty(entry.Prefix) ? "000" : entry.Prefix;
            var children = entry.Children.Where(c => Types.ContainsKey(c.Target) || StandardCatalog.Contains(c.Target) || ProjectEntries.ContainsKey(c.Target))
                .Select(c => new ChildRelationshipDef(c.Name, c.Target, c.Field)).ToArray();
            var custom = n.Contains("__");
            if (!string.IsNullOrEmpty(entry.CustomSetting)) CustomSettingsTypes[n] = entry.CustomSetting;
            Types[n] = new SObjectType(n, prefix, all, children, custom);
            if (dormant) Dormant.Add(n);
            else ClaimPrefix(n, prefix);
            if (custom) LinkCustomChildRelationships();
            return true;
        }
    }

    private static void Wake(string name)
    {
        lock (LazyGate)
        {
            if (Dormant.Remove(name) && Types.TryGetValue(name, out var t)) ClaimPrefix(t.ToString(), t.getKeyPrefix());
        }
    }

    // Existing owners of a prefix keep it.
    private static void ClaimPrefix(string name, string prefix)
    {
        if (string.IsNullOrEmpty(prefix) || prefix == "000") return;
        if (!PrefixToName.TryGetValue(prefix, out var first)) { PrefixToName[prefix] = name; return; }
        sharedPrefixes ??= new(StringComparer.Ordinal);
        if (!sharedPrefixes.TryGetValue(prefix, out var list)) sharedPrefixes[prefix] = list = new() { first };
        if (!list.Contains(name)) list.Add(name);
    }

    internal static SObjectType GetReferenced(string name)
    {
        if (!string.IsNullOrEmpty(name) && !Types.ContainsKey(name)) Materialize(name, true);
        return Types.TryGetValue(name ?? "", out var t) ? t : GetType(name);
    }

    private static FieldDef ToDef(string owner, StandardCatalog.Field f)
    {
        var type = Enum.TryParse<DisplayType>(f.Type, true, out var t) ? t : DisplayType.STRING;
        var rel = f.ReferenceTo == null ? null : f.Name.EndsWith("__c", StringComparison.OrdinalIgnoreCase) ? null : f.ParentName;
        return new FieldDef(owner, f.Name, type, rel, f.ReferenceTo, true, f.Picklist);
    }

    // ---- Called by code the transpiler generates for a project ----

    public static void ActivateCatalogObject(string name, string clrName, Func<SObject> factory)
    {
        if (clrName != null && clrName != name) Aliases[clrName] = name;
        if (!Materialize(name)) RegisterCustom(name);
        if (factory != null) Factories[name] = factory;
    }

    // Adds catalog fields that a built-in object lacks. Fields already defined win.
    public static void ExtendFromCatalog(string name, params string[] fields)
    {
        if (!Materialize(name)) return;
        var type = Types[name];
        var entry = CatalogEntry(name);
        if (entry == null) return;
        var map = type.getDescribe().fields.getMap();
        foreach (var field in fields)
        {
            if (entry.Find(field) is { } f && !map.containsKey(f.Name)) ExtendGenerated(type.ToString(), ToDef(type.ToString(), f));
        }
    }

    public static void LinkCatalogChild(string parent, string relationship, string child, string field)
    {
        if (!Materialize(parent) || !Materialize(child, true)) return;
        var d = Types[parent].getDescribe();
        if (d.getChildRelationships().Any(c => string.Equals(c.getRelationshipName(), relationship, StringComparison.OrdinalIgnoreCase))) return;
        if (!Types[child].getDescribe().fields.getMap().containsKey(field)) ExtendFromCatalog(child, field);
        d.AddChildRelationship(new ChildRelationshipDef(relationship, child, field));
    }

    // One object from a project schema file or inferred from metadata, encoded by the transpiler.
    public static void DefineProjectObject(string name, string prefix, string flags, string customSetting, string[] fields, string[] children)
    {
        var entry = new StandardCatalog.Entry { Name = name, Prefix = prefix ?? "", Flags = flags ?? "", CustomSetting = customSetting };
        foreach (var encoded in fields)
        {
            var p = encoded.Split('\u001f');
            entry.Fields.Add(new StandardCatalog.Field
            {
                Name = p[0], Type = p[1], ReferenceTo = p[2].Length > 0 ? p[2] : null, Relationship = p[3].Length > 0 ? p[3] : null,
                Picklist = p[4].Length > 0 ? p[4].Split('\u001e') : null
            });
        }
        foreach (var encoded in children)
        {
            var p = encoded.Split('\u001f');
            entry.Children.Add(new StandardCatalog.Child(p[0], p[1], p[2], false));
        }
        lock (LazyGate)
        {
            if (Types.TryGetValue(name, out var type))
            {
                var owner = type.ToString();
                var map = type.getDescribe().fields.getMap();
                ExtendGenerated(owner, entry.Fields.Where(f => !map.containsKey(f.Name)).Select(f => ToDef(owner, f)).ToArray());
                foreach (var c in entry.Children) type.getDescribe().AddChildRelationship(new ChildRelationshipDef(c.Name, c.Target, c.Field));
                return;
            }
            ProjectEntries[name] = entry;
        }
    }

    public static void MaterializeProjectObject(string name) => Materialize(name);
}
