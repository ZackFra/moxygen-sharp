using Apex.System;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Apex.System
{
    public partial class DescribeFieldResult
    {
        // Null when the schema is too thin to say whether the field can key a reference.
        internal bool? KeysReference()
        {
            var type = objectType?.ToString();
            if (isExternalID() || isIdLookup()) return true;
            if (Org != null) return false;
            if (Metadata != null) return isUnique();
            if (type == null || getName().EndsWith("__c", StringComparison.OrdinalIgnoreCase)) return null;
            if (IsPlainName && type is "Campaign" or "Product2" or "Pricebook2" or "Asset" or "Solution") return true;
            if (getName() is "CaseNumber" or "ContractNumber" or "OrderNumber") return true;
            return type is "Account" or "Contact" or "Lead" or "Opportunity" or "Case" or "Campaign" or "User" ? false : null;
        }
    }

    public partial class SObject
    {
        private HashSet<string> putParents;

        private void NoteUserParent(string name, SObject value)
        {
            if (name == null) return;
            if (value != null && value.Id == null && CalledByUser()) (putParents ??= new HashSet<string>(StringComparer.OrdinalIgnoreCase)).Add(name);
            else putParents?.Remove(name);
        }

        internal bool HasReferenceParents => HasAssignedParents || putParents is { Count: > 0 };

        internal Database.Error CheckReferenceParents()
        {
            var names = new HashSet<string>(assignedParents ?? Enumerable.Empty<string>(), StringComparer.OrdinalIgnoreCase);
            if (putParents != null) names.UnionWith(putParents);
            foreach (var relationship in names)
            {
                if (!parents.TryGetValue(relationship, out var parent) || parent == null || parent.Id != null) continue;
                var field = SoqlCompat.Relationship(ApiName, relationship);
                if (field == null) continue;
                var target = field.getReferenceTo().Count == 1 ? field.getReferenceTo()[0].ToString() : parent.ApiName;
                if (target == null || target.EndsWith("__mdt", StringComparison.OrdinalIgnoreCase) || SoqlCompat.FieldsOf(target) == null) continue;
                var keys = parent.RawFields.Where(p => p.Value != null).Select(p => (p.Key, p.Value, Field: SoqlCompat.Field(target, p.Key))).ToList();
                if (keys.Any(k => k.Field == null)) continue;
                keys = keys.Where(k => !k.Field.isCalculated()).ToList();
                var known = keys.Select(k => k.Field.KeysReference()).ToList();
                if (known.Contains(null)) continue;
                if (keys.Count == 0 && (putParents?.Contains(relationship) == true || SoqlCompat.Field(target, "Name")?.KeysReference() == null && SoqlCompat.Field(target, "LastName")?.KeysReference() == null)) continue;

                string message = null;
                if (GetStoredField(field.getName()) != null) message = $"Cannot specify both an external ID reference {field.getRelationshipName()} and a salesforce id, {field.getName()}";
                else if (keys.Count == 0) message = $"No fields provided in an external foreign key reference in entity: {target}";
                else if (keys.Count > 1) message = $"More than 1 field provided in an external foreign key reference in entity: {target}";
                else if (known[0] == false) message = $"Field name provided, {keys[0].Field.getName()} is not an External ID or indexed field for {target}";
                if (message != null) return Wide11BCompat.Error("INVALID_FIELD", message);

                var key = keys[0];
                var name = key.Field.getName();
                if (target == "User") SoqlCompat.Seed?.Invoke("User");
                var found = LocalDatabase.QueryHandler?.Invoke($"SELECT Id FROM {target} WHERE {name} = :k0 LIMIT 2", new Map<string, object> { ["k0"] = key.Value });
                var shown = Convert.ToString(key.Value, CultureInfo.InvariantCulture);
                if (found == null || found.Count == 0) return Wide11BCompat.Error("INVALID_FIELD", $"Foreign key external ID: {shown} not found for field {name} in entity {target}");
                if (found.Count > 1) return Wide11BCompat.Error("INVALID_FIELD", $"Foreign key external ID: {shown} found more than once for field {name} in entity {target}");
                put(field.getName(), found[0].Id);
                parents.Remove(relationship);
                assignedParents?.Remove(relationship);
                putParents?.Remove(relationship);
            }
            return null;
        }

        internal Apex.SObjects.Name NamedParent()
        {
            var held = HeldParent("Parent");
            if (held == null) return null;
            if (held is Apex.SObjects.Name named) return named;
            var shown = Wide13BSoql.AsName(held, SoqlCompat.Stored(held.Id));
            parents["Parent"] = shown;
            return shown;
        }

        internal SObject HeldParent(string name) => parents.TryGetValue(name, out var p) ? p : null;
    }

    public static partial class RelationshipAccess
    {
        // Resolves references by external id, failing only the rows whose reference is unusable.
        internal static List<T> WithParents<T>(List<SObject> records, bool allOrNone, string operation, Func<List<SObject>, List<T>> run) where T : Database.SaveResult, new()
        {
            T[] preset = null;
            if (records != null && CorpusApiRuntime.IsDeletedHandler != null && LocalDatabase.QueryHandler != null)
            {
                DmlException failure = null;
                for (var i = 0; i < records.Count; i++)
                {
                    if (records[i] is not { HasReferenceParents: true } record || record.CheckReferenceParents() is not { } error) continue;
                    var id = operation == "insert" ? null : record.Id;
                    if (allOrNone)
                    {
                        failure ??= new DmlException(TriggerDispatcher.DmlMessage(operation, i, id?.ToString(), error));
                        failure.AddDmlError(i, id?.ToString(), error);
                        continue;
                    }
                    (preset ??= new T[records.Count])[i] = Wide11BCompat.Failed<T>(error, id);
                }
                if (failure != null) throw failure;
            }
            if (preset == null) { Resolve(records); return run(records); }
            return Wide11BCompat.Splice(records, preset, kept => { Resolve(kept); return run(kept); });
        }
    }

    internal static class Wide13BSoql
    {
        private static readonly Regex Column = new(@"^(?<rel>What|Who|Parent)\.(?<f>\w+)$", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        internal static Func<string, Map<string, object>, List<SObject>> Wrap(Func<string, Map<string, object>, List<SObject>> run) => (q, b) =>
        {
            var rows = run(q, b);
            if (rows != null && rows.Count > 0 && q != null && q.IndexOf('.') >= 0) Shape(q, rows);
            return rows;
        };

        private static void Shape(string soql, List<SObject> rows)
        {
            var type = rows[0]?.ApiName;
            if (type is not ("Note" or "Attachment" or "Task" or "Event")) return;
            var shape = SoqlCompat.Parse(soql);
            if (shape == null || shape.Alias != null || shape.Has("GROUP BY") || shape.Select.Contains("typeof", StringComparison.OrdinalIgnoreCase)) return;
            foreach (var group in SoqlCompat.Split(shape.Select).Select(c => Column.Match(c)).Where(m => m.Success).GroupBy(m => m.Groups["rel"].Value, StringComparer.OrdinalIgnoreCase))
            {
                var link = Wide12BSoql.PolyLink(type, group.Key);
                if (link == null) continue;
                var fields = group.Select(m => Wide12BSoql.NameField(m.Groups["f"].Value)).ToArray();
                if (fields.Contains(null)) continue;
                var rel = link.Substring(0, link.Length - 2);
                foreach (var row in rows)
                {
                    if (row?.Id == null) continue;
                    var held = row.HeldParent(rel);
                    if (held == null || held.NamedType != null) continue;
                    var stored = SoqlCompat.Stored(held.Id ?? SoqlCompat.Stored(row.Id)?.GetStoredField(link));
                    if (stored != null)
                    {
                        var shown = AsName(held, stored, fields);
                        shown.TrackName(new HashSet<string>(fields.Append("Id"), StringComparer.OrdinalIgnoreCase));
                        row.AdoptParent(rel, shown);
                    }
                }
            }
        }

        internal static Apex.SObjects.Name AsName(SObject held, SObject stored, IEnumerable<string> fields = null)
        {
            stored ??= held;
            var shown = new Apex.SObjects.Name { HideNullFields = true, NamedType = stored.ApiName };
            shown.PutInternal("Id", held.Id ?? stored.Id);
            foreach (var f in fields ?? held.RawFields.Select(p => Wide12BSoql.NameField(p.Key)).Where(f => f != null).ToArray())
            {
                if (f == "Id") continue;
                shown.PutInternal(f, f == "Type" ? stored.ApiName : held.GetStoredField(f) ?? Wide12BSoql.NameValue(stored, f));
            }
            return shown;
        }

        // A cast of a polymorphic parent to Name.
        internal static object Cast<T>(object value)
        {
            if (typeof(T) != typeof(Apex.SObjects.Name) || value is not SObject { ApiName: not null } record || record.Id == null || record.ApiName == "AggregateResult") return value;
            return AsName(record, SoqlCompat.Stored(record.Id));
        }
    }
}

namespace Apex.SObjects
{
    public partial class Name
    {
        public string Alias { get => TextField("Alias"); set => put("Alias", value); }
        public string Title { get => TextField("Title"); set => put("Title", value); }
        public string Username { get => TextField("Username"); set => put("Username", value); }
        public string MiddleName { get => TextField("MiddleName"); set => put("MiddleName", value); }
        public bool? IsActive { get => GeneratedFieldAccess.Flag(get("IsActive")); set => put("IsActive", value); }
        public Apex.System.ID UserRoleId { get => GeneratedFieldAccess.Ref(get("UserRoleId")); set => put("UserRoleId", value); }
        public Apex.System.ID ProfileId { get => GeneratedFieldAccess.Ref(get("ProfileId")); set => put("ProfileId", value); }
    }
}
