using System.Text.RegularExpressions;

namespace Apex.System
{
    public static partial class Wide7BCompat
    {
        private const RegexOptions Any = RegexOptions.IgnoreCase | RegexOptions.Compiled;
        private const string Dotted = @"([A-Za-z]\w*(?:\.[A-Za-z]\w*)+)";
        private static readonly Regex PathItem = new("^" + Dotted + "$", RegexOptions.Compiled);
        private static readonly Regex PathCall = new(@"^[A-Za-z_]\w*\s*\(\s*" + Dotted + @"\s*\)(?:\s+[A-Za-z]\w*)?$", RegexOptions.Compiled);
        private static readonly Regex PathAliased = new("^" + Dotted + @"(?:\s+[A-Za-z]\w*)?$", RegexOptions.Compiled);
        private static readonly Regex PathOrdered = new("^" + Dotted + @"(?:\s+(?:ASC|DESC))?(?:\s+NULLS\s+(?:FIRST|LAST))?$", Any);
        private static readonly Regex PathCondition = new(@"(?<![\w.:$])" + Dotted + @"\s*(?:!=|<>|<=|>=|=|<|>|\bNOT\s+(?:IN|LIKE)\b|\b(?:IN|LIKE|INCLUDES|EXCLUDES)\b)", Any);
        private static readonly Regex BoundPath = new(@":\s*[\w.]+(\(\))?", RegexOptions.Compiled);
        private static readonly HashSet<string> AccessColumns = new(("Id RecordId HasReadAccess HasEditAccess HasDeleteAccess HasTransferAccess HasAllAccess MaxAccessLevel").Split(' '), StringComparer.OrdinalIgnoreCase);

        private static QueryException NoSuch(string name, string target) =>
            new($"No such column '{name}' on entity '{target}'. If you are attempting to use a custom field, be sure to append the '__c' after the custom field name. Please reference your WSDL or the describe call for the appropriate names.");

        private static string Checkable(string name)
        {
            if (name == null || !SchemaCatalog.Contains(name) || Phantoms.Contains(name)) return null;
            var target = SchemaCatalog.GetType(name).getDescribe().getName();
            if (target.EndsWith("__c", StringComparison.OrdinalIgnoreCase))
                return ObjectMetadata.For(target) == null || ProjectNamespace.Prefix != null || !Wide16BDml.Custom(target) ? null : target;
            return OrgACompat.Object(target) == null ? null : target;
        }

        private static bool Lacks(string target, string name)
        {
            if (Common.Contains(name) || Keywords.Contains(name) || StandardCatalog.Count == 0) return false;
            var fields = SoqlCompat.FieldsOf(target);
            if (fields == null || fields.ContainsKey(name)) return false;
            if (name.Contains("__"))
            {
                if (ProjectNamespace.Prefix != null) return false;
                if (!name.EndsWith("__c", StringComparison.OrdinalIgnoreCase) || name.IndexOf("__", StringComparison.Ordinal) != name.Length - 3) return false;
                if (fields.ContainsKey(name[..^3] + "Latitude__s") || fields.ContainsKey(name[..^3] + "Street__s")) return false;
            }
            else if (!target.Contains("__") && (StandardCatalog.Get(target)?.Find(name) != null || OrgACompat.Find(target, name) != null || StandardFieldDescribe.Find(target, name) != null)) return false;
            return !CorpusApiRuntime.All(target).Take(50).Any(r => r.isSet(name));
        }

        // Columns read through parents and inside subqueries.
        private static void CheckRelatedColumns(string target, SoqlCompat.Shape shape, bool child)
        {
            if (shape.Alias != null || shape.Select.Contains("typeof", StringComparison.OrdinalIgnoreCase)) return;
            var grouped = shape.Has("GROUP BY");
            void Check(string path)
            {
                if (!path.Contains('.')) { if (child && Lacks(target, path)) throw NoSuch(path, target); return; }
                CheckPathColumn(target, path, grouped);
            }
            if (child || shape.Select.Contains('.') || shape.Select.Contains('('))
                foreach (var item in SoqlCompat.Split(shape.Select))
                {
                    Match m;
                    if (item.StartsWith('(') && item.EndsWith(')'))
                    {
                        if (child || SoqlCompat.Parse(item[1..^1]) is not { } sub) continue;
                        if (Checkable(SoqlCompat.Child(target, sub.From)?.getChildSObject().ToString()) is { } inner) CheckRelatedColumns(inner, sub, true);
                    }
                    else if (PathItem.IsMatch(item) || child && Plain.IsMatch(item)) Check(item);
                    else if (grouped && (m = PathAliased.Match(item)).Success) Check(m.Groups[1].Value);
                    else if ((m = PathCall.Match(item)).Success || child && (m = Call.Match(item)).Success && !item.StartsWith("FIELDS", StringComparison.OrdinalIgnoreCase)) Check(m.Groups[1].Value);
                }
            if (shape.Get("WHERE") is { } where && (child || where.Contains('.')))
            {
                var masked = DataCompatRuntime.Mask(where);
                for (var m = Inner.Match(masked); m.Success; m = Inner.Match(masked))
                {
                    var end = SoqlCompat.Close(masked, m.Index);
                    if (end < 0) { masked = masked[..m.Index]; break; }
                    masked = masked[..m.Index] + new string(' ', end - m.Index + 1) + masked[(end + 1)..];
                }
                masked = BoundPath.Replace(masked, " 0 ");
                foreach (Match m in PathCondition.Matches(masked)) Check(m.Groups[1].Value);
                if (child) foreach (Match m in Condition.Matches(masked)) Check(m.Groups[1].Value);
            }
            if (grouped)
                foreach (var item in SoqlCompat.Split(shape.Get("GROUP BY"))) if (PathItem.IsMatch(item)) Check(item);
            if (!grouped && shape.Get("ORDER BY") is { } order && (child || order.Contains('.')))
                foreach (var item in SoqlCompat.Split(order))
                    if (PathOrdered.Match(item) is { Success: true } o) Check(o.Groups[1].Value);
                    else if (child && Ordered.Match(item) is { Success: true } p) Check(p.Groups[1].Value);
        }

        private static void CheckPathColumn(string target, string path, bool grouped)
        {
            var parts = path.Split('.');
            var at = target;
            var i = SoqlCompat.Same(parts[0], target) && SoqlCompat.Relationship(target, parts[0]) == null ? 1 : 0;
            var leaf = parts[^1];
            void Fail(string entity) => throw (grouped ? new QueryException($"Invalid field: '{path}'") : NoSuch(leaf, entity));
            if (i == parts.Length - 1) return;
            for (; i < parts.Length - 1; i++)
            {
                var name = parts[i];
                var last = i == parts.Length - 2;
                if (SoqlCompat.Same(name, "UserRecordAccess"))
                {
                    if (last && !AccessColumns.Contains(leaf) && SoqlCompat.Field("UserRecordAccess", leaf) == null) Fail("UserRecordAccess");
                    return;
                }
                var rel = SoqlCompat.Relationship(at, name);
                var refs = rel?.getReferenceTo();
                var poly = Wide12BSoql.PolyLink(at, name) != null || refs is { Count: > 1 }
                    || SoqlCompat.Same(name, "Owner") && (at.Contains("__") || OrgACompat.Find(at, "OwnerId")?.Has(OrgACompat.F.NamePointing) == true);
                if (poly)
                {
                    if (!last || leaf.Contains("__") || Common.Contains(leaf) || StandardCatalog.Count == 0 || Wide12BSoql.NameField(leaf) != null || StandardCatalog.Get("Name")?.Find(leaf) != null) return;
                    if (refs != null && refs.Any(r => SoqlCompat.Field(r.ToString(), leaf) != null || StandardCatalog.Get(r.ToString())?.Find(leaf) != null)) return;
                    if (SoqlCompat.Same(name, "Owner") && (SoqlCompat.Field("User", leaf) != null || StandardCatalog.Get("User")?.Find(leaf) != null)) return;
                    Fail("Name");
                }
                if (refs is not { Count: 1 }) return;
                at = Checkable(refs[0].ToString());
                if (at == null) return;
            }
            if (Lacks(at, leaf)) Fail(at);
        }
    }

    internal static partial class Wide16BSoql
    {
        private static readonly Regex DottedBind = new(@"(?:[=<>]|\b(?:IN|LIKE|LIMIT|OFFSET))\s*:\s*([A-Za-z_]\w*(?:\.[A-Za-z_]\w*)*)\s*([(\[])?", I);

        // Dotted binds that resolve to nothing, and calls or indexes used as binds.
        internal static void CheckDotted(string soql, string declared, Func<string, bool> known, Func<string, bool> isClass)
        {
            if (Lenient || declared == null || string.IsNullOrEmpty(soql) || soql.IndexOf(':') < 0 || LocalDatabase.QueryHandler == null) return;
            foreach (Match m in DottedBind.Matches(DataCompatRuntime.Mask(soql)))
            {
                if (m.Groups[2].Success) throw Unexpected(m.Groups[2].Value);
                var path = m.Groups[1].Value;
                var dot = path.IndexOf('.');
                if (dot < 0) continue;
                var root = path[..dot];
                if (known(root) || isClass(root)) continue;
                throw new QueryException("Variable does not exist: " + path);
            }
        }
    }
}

namespace Apex.ApexSharp
{
    public static partial class Soql
    {
        private static void CheckDottedBinds(string soql, object scope, string declared) =>
            Apex.System.Wide16BSoql.CheckDotted(soql, declared,
                name => MentionsMember(scope, name),
                name => (scope as global::System.Type ?? scope?.GetType()) is { } owner
                    && owner.Assembly.GetTypes().Any(t => t.Namespace == owner.Namespace && t.Name.Equals(name, StringComparison.OrdinalIgnoreCase)));
    }
}
