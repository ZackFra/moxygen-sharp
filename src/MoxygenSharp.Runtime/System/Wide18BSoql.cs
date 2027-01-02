using System.Text.RegularExpressions;

namespace Apex.System
{

internal static partial class Wide16BSoql
{
    private const string Advice = " If you are attempting to use a custom relationship, be sure to append the '__r' after the custom relationship name. Please reference your WSDL or the describe call for the appropriate names.";
    private static readonly Regex DottedPath = new(@"(?<![\w.:$])(?<!:\s+)([A-Za-z_]\w*(?:\.[A-Za-z_]\w*)+)", RegexOptions.Compiled);
    private static readonly Regex BoundName = new(@"(?:[=<>]|\b(?:IN|LIKE|LIMIT|OFFSET))\s*:\s*([A-Za-z_]\w*)(?![\w.\[(])(?!\s*[.\[(])", I);

    private static readonly HashSet<string> SharedParents = new(("Owner CreatedBy LastModifiedBy RecordType UserRecordAccess MasterRecord Parent ActivityRecurrence2 ActivityRecurrence2Exception Seller SourceProduct").Split(' '), StringComparer.OrdinalIgnoreCase);
    private static readonly HashSet<string> SharedChildren = new((
        "ActivityHistories OpenActivities LookedUpFromActivities Tasks Events Emails Attachments Notes NotesAndAttachments CombinedAttachments " +
        "ContentDocumentLinks AttachedContentDocuments AttachedContentNotes ProcessInstances ProcessSteps Histories Shares Feeds FeedSubscriptionsForEntity " +
        "EntitySubscriptions TopicAssignments DuplicateRecordItems RecordActions RecordActionHistories FlowOrchestrationWorkItems ApprovalSubmissions ApprovalWorkItems " +
        "UserDefinedLabelAssignments RelatedRecords UserRecordAccess TeamMembers Solutions CaseSolutions NetworkUserHistoryRecentToRecord " +
        "FlowOrchestrationInstances VideoRelatedRecords VoiceRelatedRecords SurveySubjectEntities AuthorizationFormConsents OwnedContentDocuments S2XEventMaps GroupMembershipRequests RecordAssociatedGroups IncidentRelatedItems").Split(' '), StringComparer.OrdinalIgnoreCase);

    private static readonly Lazy<HashSet<string>> AnyChild = new(() =>
    {
        var all = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var name in StandardCatalog.Names) foreach (var c in StandardCatalog.Get(name).Children) all.Add(c.Name);
        return all;
    });

    private static QueryException NoRelation(string name, bool child) =>
        new($"Didn't understand relationship '{name}' in {(child ? "FROM part of query call" : "field path")}." + Advice);

    // Custom relationships are judged only when the project declares its own schema.
    private static bool Checkable(string target, string name)
    {
        if (ProjectNamespace.Prefix != null || StandardCatalog.Count == 0) return false;
        if (!name.Contains("__")) return true;
        return name.EndsWith("__r", StringComparison.OrdinalIgnoreCase) && name.IndexOf("__", StringComparison.Ordinal) == name.Length - 3;
    }

    private static void CheckRelations(string target, SoqlCompat.Shape shape, bool child)
    {
        if (shape.Alias != null || shape.Select.Contains("typeof", StringComparison.OrdinalIgnoreCase)) return;
        if (shape.Select.Contains('(') || shape.Select.Contains('.'))
            foreach (var item in SoqlCompat.Split(shape.Select))
            {
                if (item.StartsWith('(') && item.EndsWith(')'))
                {
                    var sub = SoqlCompat.Parse(item[1..^1]);
                    if (sub == null || !Name.IsMatch(sub.From)) continue;
                    var rel = SoqlCompat.Child(target, sub.From);
                    if (rel != null)
                    {
                        if (!child && Known(rel.getChildSObject().ToString()) is { } inner) CheckRelations(inner, sub, true);
                    }
                    else if (UnknownChild(target, sub.From)) throw NoRelation(sub.From, true);
                }
                else CheckPaths(target, item);
            }
        foreach (var (clause, body) in shape.Clauses)
        {
            if (clause is not ("WHERE" or "GROUP BY" or "HAVING" or "ORDER BY") || !body.Contains('.')) continue;
            var masked = DataCompatRuntime.Mask(body);
            for (var s = Inner.Match(masked); s.Success; s = Inner.Match(masked))
            {
                var end = SoqlCompat.Close(masked, s.Index);
                if (end < 0) { masked = ""; break; }
                masked = masked[..s.Index] + new string(' ', end - s.Index + 1) + masked[(end + 1)..];
            }
            CheckPaths(target, masked);
        }
    }

    private static bool UnknownChild(string target, string name)
    {
        if (target is "Task" or "Event" && SoqlCompat.Same(name, "Histories")) return true;
        if (!Checkable(target, name) || SharedChildren.Contains(name)) return false;
        if (name.Contains("__")) return !Wide18BSchema.MayRelate(name);
        if (target.Contains("__")) return !AnyChild.Value.Contains(name);
        var entry = StandardCatalog.Get(target);
        return entry != null && !entry.Children.Any(c => SoqlCompat.Same(c.Name, name)) && !AnyChild.Value.Contains(name);
    }

    private static void CheckPaths(string target, string text)
    {
        if (!text.Contains('.')) return;
        foreach (Match m in DottedPath.Matches(text))
        {
            var parts = m.Value.Split('.');
            var at = target;
            for (var i = SoqlCompat.Same(parts[0], target) ? 1 : 0; i < parts.Length - 1 && at != null; i++)
            {
                var name = parts[i];
                var rel = SoqlCompat.Relationship(at, name);
                if (rel != null)
                {
                    var refs = rel.getReferenceTo();
                    at = refs is { Count: 1 } ? Known(refs[0].ToString()) : null;
                    continue;
                }
                if (UnknownParent(at, name)) throw NoRelation(name, false);
                break;
            }
        }
    }

    private static bool UnknownParent(string target, string name)
    {
        if (!Checkable(target, name) || SharedParents.Contains(name)) return false;
        var fields = SoqlCompat.FieldsOf(target);
        if (fields == null) return false;
        if (name.Contains("__")) return !fields.ContainsKey(name[..^1] + "c") && !Wide18BSchema.MayRelate(name);
        if (fields.ContainsKey(name + "Id") || fields.ContainsKey(name)) return false;
        if (target.Contains("__")) return true;
        var entry = StandardCatalog.Get(target);
        if (entry == null || entry.Find(name + "Id") != null || entry.Find(name) != null) return false;
        return OrgACompat.Find(target, name + "Id") == null && StandardFieldDescribe.Find(target, name + "Id") == null
            && !CorpusApiRuntime.All(target).Take(50).Any(r => r.isSet(name + "Id"));
    }

    // Decimal numbers, currency, percentages and datetimes cannot be grouped.
    private static void CheckGroupable(string target, string name)
    {
        var f = SoqlCompat.Field(target, name);
        if (f == null) return;
        bool refused;
        if (f.Metadata is { } meta)
            refused = !meta.IsNameField && (meta.Type ?? "").ToLowerInvariant() is "number" or "currency" or "percent" or "datetime";
        else
            refused = OrgACompat.Find(target, name) is { Type: "double" or "currency" or "percent" or "datetime" } org && !org.Has(OrgACompat.F.Groupable);
        if (refused) throw new QueryException($"field '{f.getName()}' can not be grouped in a query call");
    }

    // A bind that names nothing in scope fails before any row is read.
    internal static void CheckResolved(string soql, string declared, Func<string, bool> known)
    {
        if (Lenient || declared == null || string.IsNullOrEmpty(soql) || soql.IndexOf(':') < 0 || LocalDatabase.QueryHandler == null) return;
        string[] names = null;
        foreach (Match m in BoundName.Matches(DataCompatRuntime.Mask(soql)))
        {
            var name = m.Groups[1].Value;
            if (known(name)) continue;
            names ??= declared.Split(',');
            if (names.Contains(name, StringComparer.OrdinalIgnoreCase)) continue;
            throw new QueryException("Variable does not exist: " + name);
        }
    }
}

public static class Wide18BSchema
{
    private static readonly HashSet<string> Absent = new(StringComparer.OrdinalIgnoreCase);
    public static void MarkAbsent(string names) { foreach (var n in names.Split(',')) Absent.Add(n + "__r"); }
    internal static bool MayRelate(string name) => !Absent.Contains(name);
}
}

namespace Apex.ApexSharp
{
    public static partial class Soql
    {
        private static Apex.System.Map<string, object> ResolveStrictBinds(ref string soql, object scope, object[] locals)
        {
            var binds = ResolveBinds(ref soql, scope, locals);
            if (locals is { Length: >= 2 } && locals[^2] as string == "#declared" && locals[^1] is string declared)
            {
                CheckDottedBinds(soql, scope, declared);
                Apex.System.Wide16BSoql.CheckResolved(soql, declared, name =>
                    Apex.System.SoqlCompat.TryBind(binds, name, out _) || TryResolve(new[] { name }, new Dictionary<string, object>(), scope, out _) || MentionsMember(scope, name));
            }
            return binds;
        }

        // Members the transpiler renamed still count as present.
        private static bool MentionsMember(object scope, string name)
        {
            const global::System.Reflection.BindingFlags all = global::System.Reflection.BindingFlags.Public | global::System.Reflection.BindingFlags.NonPublic
                | global::System.Reflection.BindingFlags.Static | global::System.Reflection.BindingFlags.Instance | global::System.Reflection.BindingFlags.DeclaredOnly;
            for (var outer = scope as global::System.Type ?? scope?.GetType(); outer != null; outer = outer.DeclaringType)
                for (var t = outer; t != null && t != typeof(object); t = t.BaseType)
                    foreach (var m in t.GetMembers(all))
                        if (m is not global::System.Reflection.MethodInfo && m.Name.Contains(name, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }
    }
}
