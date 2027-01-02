using System.Text.RegularExpressions;

namespace Apex.System;

internal sealed partial class Wide19MOrder
{
    // The lookup a subquery row carries without the query naming it.
    internal string W23BHiddenLink;

    private void W23BNoteLink(string target, string key, SoqlCompat.Shape shape)
    {
        if (key == null) return;
        foreach (var item in SoqlCompat.Split(shape.Select))
        {
            var text = item.Trim();
            if (Sub.IsMatch(text)) continue;
            if (Wrapped.Match(text) is { Success: true } call) text = call.Groups[1].Value;
            var parts = text.Split('.');
            var at = parts.Length > 1 && (SoqlCompat.Same(parts[0], shape.Alias) || SoqlCompat.Same(parts[0], shape.From)) ? 1 : 0;
            if (parts.Length == at + 1 ? SoqlCompat.Same(parts[at], key) : SoqlCompat.Same(SoqlCompat.Relationship(target, parts[at])?.getName(), key)) return;
        }
        W23BHiddenLink = key;
    }
}

// Access rules for rows read by SOQL or SOSL, observed on a live org.
public partial class SObject
{
    private static readonly bool W23BLenientFields = Environment.GetEnvironmentVariable("MOXYGEN_LENIENT_FIELDS") == "1";
    private static readonly Regex W23BWrappedItem = new(@"^(?:toLabel|format|convertCurrency|convertTimezone)\s*\(\s*([A-Za-z_][\w.]*)\s*\)$", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex W23BTypeOfItem = new(@"\bTYPEOF\s+(?<rel>[A-Za-z_]\w*)\b.*?\bEND\b", RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.Singleline);
    private static readonly Regex W23BFieldsItem = new(@"^FIELDS\s*\(\s*\w+\s*\)$", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex W23BLeadWord = new(@"^\s*(?:(?:toLabel|format|convertCurrency|convertTimezone)\s*\(\s*)?([A-Za-z_]\w*)\s*\.\s*([A-Za-z_]\w*)?", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    // Relationships named by a query whose select list is otherwise not followed.
    private HashSet<string> w23bNamedParents;
    private bool w23bLinkWritten;

    private static string W23BUnwrapped(string text) => text.IndexOf('(') > 0 && W23BWrappedItem.Match(text) is { Success: true } m ? m.Groups[1].Value : text;

    private static void W23BTrackNamedParents(SoqlCompat.Shape shape, IEnumerable<SObject> rows)
    {
        var target = shape.From;
        var names = new HashSet<string>(ProjectNamespace.Comparer);
        var select = W23BTypeOfItem.Replace(shape.Select, m => { names.Add(m.Groups["rel"].Value); return "Id"; });
        foreach (var item in SoqlCompat.Split(select))
        {
            var text = item.Trim();
            if (text.StartsWith('(') || W23BFieldsItem.IsMatch(text)) continue;
            if (W23BLeadWord.Match(text) is { Success: true } m)
            {
                var lead = m.Groups[1].Value;
                names.Add(lead);
                if (SoqlCompat.Same(lead, target) || SoqlCompat.Same(lead, shape.Alias)) names.Add(m.Groups[2].Value);
                continue;
            }
            if (!PlainPath.IsMatch(W23BUnwrapped(text))) return;
        }
        foreach (var row in rows)
            if (row != null && SoqlCompat.Same(row.ApiName, target) && !ReferenceEquals(row, SoqlCompat.Stored(row.GetStoredField("Id"))))
            {
                row.w23bNamedParents = names;
                row.TrackRelated(shape.Text);
            }
    }

    internal void W23BCopyNamedParents(SObject from) { w23bNamedParents = from.w23bNamedParents; w23bLinkWritten = from.w23bLinkWritten; }

    private void W23BCheckNamedParent(string name)
    {
        if (name == null || w23bNamedParents.Contains(name) || SecurityRuntime.InEngine || parents.ContainsKey(name)) return;
        W23BRefuseParent(name);
    }

    private void W23BRefuseParent(string name)
    {
        if (assignedParents?.Contains(name) == true || stripped != null) return;
        var key = name.EndsWith("__r", StringComparison.OrdinalIgnoreCase) ? name[..^3] + "__c" : name + "Id";
        var rel = SoqlCompat.Field(ApiName, key);
        if (rel == null || rel.getType() != DisplayType.REFERENCE || rel.getRelationshipName() is not { Length: > 0 } shown || !SoqlCompat.Same(shown, name)) return;
        if (stripped?.Contains(key) == true || !ReadByUser()) return;
        throw new SObjectException($"SObject row was retrieved via SOQL without querying the requested field: {ApiName}.{shown}");
    }

    private bool W23BHidesLink(string field) =>
        related?.W23BHiddenLink is { } link && !w23bLinkWritten && field != null && SoqlCompat.Same(link, field) && !SecurityRuntime.InEngine;

    private void W23BCheckLink(string field)
    {
        if (W23BHidesLink(field) && ReadByUser())
            throw new SObjectException($"SObject row was retrieved via SOQL without querying the requested field: {ApiName}.{related.W23BHiddenLink}");
    }

    private void W23BNoteLinkWrite(string field)
    {
        if (related.W23BHiddenLink is { } link && field != null && SoqlCompat.Same(link, field) && !SecurityRuntime.InEngine && ReadByUser()) w23bLinkWritten = true;
    }

    // get() takes a field name only; relationship paths go through getSObject().
    private void W23BRefuseDotted(string field)
    {
        if (W23BLenientFields || SecurityRuntime.InEngine || fields.ContainsKey(field) || KnownFor() == null || !CalledByUser()) return;
        throw new SObjectException($"Invalid field {field} for {ApiName}");
    }

    private object W23BStoredValue(string field, object value) =>
        value is Map<string, object> parts && field.EndsWith("Address", StringComparison.OrdinalIgnoreCase) && !W23BLenientFields
        && SoqlCompat.Field(ApiName, field)?.getType() == DisplayType.ADDRESS && ReadByUser() ? Address.FromJson(parts) : Coerce(field, value);

    // An address exists only on rows whose query selected it.
    internal bool W23BAddressRead(string prefix, out Address address)
    {
        address = null;
        if (W23BLenientFields || SecurityRuntime.InEngine || LocalDatabase.QueryHandler == null) return false;
        var field = prefix + "Address";
        var describe = SoqlCompat.Field(ApiName, field);
        if (describe == null || describe.getType() != DisplayType.ADDRESS) return false;
        if (fields.TryGetValue(field, out var held))
        {
            if (held is Address a) { address = a; return true; }
            return false;
        }
        if (selected != null || related != null)
        {
            if (selected != null ? selected.Contains(field) : related.Tracks(field)) return false;
            if (!W23BAddressByUser()) return false;
            throw new SObjectException($"SObject row was retrieved via SOQL without querying the requested field: {ApiName}.{describe.getName()}");
        }
        if (FieldOrder is { HashOrdered: false } || queriedInputs != null || QueriedFields != null || triggerReadOnly || LiveFormulas || HideNullFields || stripped != null) return false;
        if (GetStoredField("Id") is { } id && (ReferenceEquals(this, SoqlCompat.Stored(id)) || Id != null && ReferenceEquals(this, TriggerDispatcher.Find(Id)))) return false;
        return W23BAddressByUser();
    }

    [global::System.Runtime.CompilerServices.MethodImpl(global::System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static bool W23BAddressByUser()
    {
        for (var skip = 1; skip < 14; skip++)
        {
            var method = new global::System.Diagnostics.StackFrame(skip, false).GetMethod();
            if (method == null) return false;
            var type = method.DeclaringType;
            if (type == null || type.Assembly.IsDynamic || type.Namespace is "System.Dynamic" or "Microsoft.CSharp.RuntimeBinder") continue;
            if (typeof(SObject).IsAssignableFrom(type) || type == typeof(Address) || type.Name == "GeneratedFieldAccess") continue;
            return ExceptionOrigin.IsUser(type.Assembly) && type.Namespace != "Moxygen" && !type.Name.StartsWith("Moxygen");
        }
        return false;
    }

    // Rows of one result share the instance of a common parent.
    private static void W23BShareParents(IEnumerable<SObject> rows)
    {
        Dictionary<(string, string), SObject> seen = null;
        W23BShare(rows, ref seen, "");
    }

    private static void W23BShare(IEnumerable<SObject> rows, ref Dictionary<(string, string), SObject> seen, string scope)
    {
        foreach (var row in rows)
        {
            if (row == null) continue;
            if (row.parents.Count > 0)
            {
                List<(string, SObject)> swaps = null;
                foreach (var (name, parent) in row.parents)
                {
                    if (parent == null || parent.NamedType != null || parent.HideNullFields || parent.related == null || parent.GetStoredField("Id") is not { } id) continue;
                    var key = (scope + "/" + name.ToLowerInvariant(), Convert.ToString(id));
                    seen ??= new();
                    if (seen.TryGetValue(key, out var first)) { if (!ReferenceEquals(first, parent)) (swaps ??= new()).Add((name, first)); }
                    else
                    {
                        seen[key] = parent;
                        if (parent.parents.Count > 0) W23BShare(new[] { parent }, ref seen, key.Item1);
                    }
                }
                if (swaps != null) foreach (var (name, first) in swaps) row.parents[name] = first;
            }
            foreach (var (name, list) in row.children)
                if (list != null) W23BShare(list, ref seen, scope + ">" + name.ToLowerInvariant());
        }
    }

    private void W23BCheckNamedField(string field)
    {
        if (W23BLenientFields || SecurityRuntime.InEngine || nameFields.Contains(field) || fields.ContainsKey(field) || !ReadByUser()) return;
        CheckNameField(field);
    }
}
