using System.Text.RegularExpressions;
using AccessLevel = Apex.System.System.AccessLevel;

namespace Apex.System;

public partial class QueryException
{
    internal Map<string, Set<string>> Inaccessible;
    public Map<string, Set<string>> getInaccessibleFields() => Inaccessible ?? new Map<string, Set<string>>();
}

public partial class DmlException
{
    internal Map<string, Set<string>> Inaccessible;
    public Map<string, Set<string>> getInaccessibleFields() => Inaccessible ?? new Map<string, Set<string>>();
}

public static partial class StatusCode
{
    public const string INSUFFICIENT_ACCESS_OR_READONLY = "INSUFFICIENT_ACCESS_OR_READONLY";
    public const string INSUFFICIENT_ACCESS = "INSUFFICIENT_ACCESS";
}

public static partial class DataCompatRuntime
{
    internal static bool IsRequiredStandard(string target, string field) =>
        Required.TryGetValue(target, out var names) && names.Contains(field, StringComparer.OrdinalIgnoreCase);
}

// Checks user-mode SOQL and DML against the effective user's permissions.
internal static partial class SecurityEnforcement
{
    private const RegexOptions I = RegexOptions.IgnoreCase | RegexOptions.Compiled;
    private static readonly Regex Clause = new(@"(?:\s+|(?<=[\'\)]))WITH\s+(USER_MODE|SYSTEM_MODE|SECURITY_ENFORCED)\b", I);
    private static readonly Regex Select = new(@"^\s*SELECT\b", I);
    private static readonly Regex From = new(@"\bFROM\s+(\w+)(?:\s+(?!(?:WHERE|USING|WITH|GROUP|HAVING|ORDER|LIMIT|OFFSET|FOR|UPDATE|ALL)\b)(\w+))?", I);
    private static readonly Regex Tail = new(@"\b(USING\s+SCOPE|WHERE|WITH|GROUP\s+BY|HAVING|ORDER\s+BY|LIMIT|OFFSET|FOR|UPDATE|ALL\s+ROWS)\b", I);
    private static readonly Regex Path = new(@"(?<![\w.:$])(?<!:\s)([A-Za-z_]\w*(?:\.[A-Za-z_]\w*)*)", RegexOptions.Compiled);
    private static readonly Regex TypeOf = new(@"\bTYPEOF\s+([\w.]+)(.*?)\bEND\b", I | RegexOptions.Singleline);

    // ---------- SOQL ----------

    public static string Strip(string soql) => Prepare(soql, AccessLevel.SYSTEM_MODE);

    public static string Prepare(string soql, AccessLevel level) => Prepare(soql, level, false);

    public static string Prepare(string soql, AccessLevel level, bool inline)
    {
        if (string.IsNullOrEmpty(soql)) return soql;
        soql = ProjectNamespace.LocalQuery(soql);
        var user = level == AccessLevel.USER_MODE;
        var enforced = false;
        if (soql.IndexOf("with", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            var m = Clause.Match(DataCompatRuntime.Mask(soql));
            if (m.Success)
            {
                var mode = m.Groups[1].Value.ToUpperInvariant();
                user |= mode == "USER_MODE";
                enforced = mode == "SECURITY_ENFORCED";
                soql = soql.Remove(m.Index, m.Length).Insert(m.Index, char.IsWhiteSpace(m.Value[0]) ? "" : " ");
            }
        }

        if ((user || enforced) && SecurityRuntime.Current() is { } grant)
        {
            var check = new QueryCheck(grant, user) { Inline = inline };
            check.Run(DataCompatRuntime.Mask(soql), null, false);
            check.Throw();
        }

        return soql;
    }

    private sealed class QueryCheck
    {
        private readonly SecurityRuntime.Grant grant;
        private readonly bool user;
        private readonly Map<string, Set<string>> denied = new();
        private string message;
        public bool Inline;

        public QueryCheck(SecurityRuntime.Grant grant, bool user) { this.grant = grant; this.user = user; }

        public void Throw()
        {
            if (message != null) throw new QueryException(message) { Inaccessible = user ? denied : null };
        }

        private bool Object(string name)
        {
            if (SecurityRuntime.Can(grant, name, AccessOp.Read)) return true;
            message ??= user ? $"sObject type '{name}' is not supported." + Wide13ACompat.Suffix(name) : "Insufficient permissions: secure query included inaccessible field";
            return false;
        }

        private void Field(string target, DescribeFieldResult field)
        {
            if (SecurityRuntime.HasFieldGrant(grant, target, field, AccessOp.Read)) return;
            var set = denied.get(target);
            if (set == null) denied.put(target, set = new Set<string>());
            set.add(field.getName());
            message ??= user
                ? $"No such column '{field.getName()}' on entity '{target}'. If you are attempting to use a custom field, be sure to append the '__c' after the custom field name. Please reference your WSDL or the describe call for the appropriate names."
                : "Insufficient permissions: secure query included inaccessible field";
        }

        public void Run(string soql, string parent, bool child)
        {
            var select = Select.Match(soql);
            if (!select.Success) return;
            var subqueries = new List<(int Start, string Text)>();
            var top = Extract(soql, subqueries);
            var from = From.Match(top);
            if (!from.Success) return;
            var target = from.Groups[1].Value;
            var alias = from.Groups[2].Success ? from.Groups[2].Value : null;
            if (child)
            {
                target = SchemaCatalog.GetType(parent).getDescribe().getChildRelationships()
                    .FirstOrDefault(c => SecurityRuntime.Same(c.getRelationshipName(), from.Groups[1].Value))?.getChildSObject()?.ToString();
            }

            if (target == null || !SchemaCatalog.Contains(target)) return;
            target = SecurityRuntime.Canonical(target);
            var list = top.Substring(select.Length, global::System.Math.Max(0, from.Index - select.Length));
            if (user && Inline && !child) CheckCount(grant, target, list, true);
            if (!Object(target))
            {
                // Every selected field of an unreadable object is inaccessible.
                if (user)
                {
                    foreach (Match m in Path.Matches(list))
                    {
                        var field = SecurityRuntime.FieldOf(target, m.Value);
                        if (field == null) continue;
                        var set = denied.get(target);
                        if (set == null) denied.put(target, set = new Set<string>());
                        set.add(field.getName());
                    }
                }

                return;
            }

            var aliases = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            list = TypeOf.Replace(list, m =>
            {
                Walk(target, m.Groups[1].Value, alias);
                foreach (Match when in Regex.Matches(m.Groups[2].Value, @"\bWHEN\s+(\w+)\s+THEN\s+(.*?)(?=\bWHEN\b|\bELSE\b|$)", I | RegexOptions.Singleline))
                {
                    if (!SchemaCatalog.Contains(when.Groups[1].Value)) continue;
                    var type = SecurityRuntime.Canonical(when.Groups[1].Value);
                    if (Object(type)) Scan(type, when.Groups[2].Value, null, null);
                }

                return " ";
            });

            foreach (var item in Split(list))
            {
                var text = Regex.Replace(item, @"\bFIELDS\s*\(\s*\w+\s*\)", " ", I).Trim();
                var named = Regex.Match(text, @"^(.*[\w)])\s+(?:AS\s+)?([A-Za-z_]\w*)$", I | RegexOptions.Singleline);
                if (named.Success)
                {
                    aliases.Add(named.Groups[2].Value);
                    text = named.Groups[1].Value;
                }

                Scan(target, text, alias, null);
            }

            foreach (var sub in subqueries)
            {
                if (sub.Start < from.Index) Run(sub.Text, target, true);
                else if (user) Run(sub.Text, target, false);
            }

            if (!user) return;
            var tail = top.Substring(from.Index + from.Length);
            var clauses = Tail.Matches(tail);
            for (var i = 0; i < clauses.Count; i++)
            {
                var kind = clauses[i].Value.ToUpperInvariant();
                var start = clauses[i].Index + clauses[i].Length;
                var end = i + 1 < clauses.Count ? clauses[i + 1].Index : tail.Length;
                if (kind == "WHERE" || kind.StartsWith("GROUP") || kind.StartsWith("ORDER") || kind == "HAVING")
                {
                    Scan(target, tail.Substring(start, end - start), alias, kind == "WHERE" ? null : aliases);
                }
            }
        }

        private void Scan(string target, string text, string alias, HashSet<string> skip)
        {
            foreach (Match m in Path.Matches(text))
            {
                var rest = text.AsSpan(m.Index + m.Length).TrimStart();
                if (rest.Length > 0 && (rest[0] == '(' || rest[0] == ':')) continue;
                if (skip != null && skip.Contains(m.Value)) continue;
                Walk(target, m.Value, alias);
            }
        }

        private void Walk(string target, string path, string alias)
        {
            var parts = path.Split('.').ToList();
            if (parts.Count > 1 && (SecurityRuntime.Same(parts[0], alias) || (SecurityRuntime.Same(parts[0], target) && Relationship(target, parts[0]) == null))) parts.RemoveAt(0);
            for (var i = 0; i < parts.Count; i++)
            {
                var field = SecurityRuntime.FieldOf(target, parts[i]);
                if (i == parts.Count - 1 && field != null) { Field(target, field); return; }
                var lookup = Relationship(target, parts[i]);
                if (lookup == null) return;
                if (user && SecurityRuntime.HiddenRelation(grant, target, lookup))
                    message ??= $"No such relation '{lookup.getRelationshipName()}' on entity '{target}'. If you are attempting to use a custom field, be sure to append the '__c' after the custom field name. Please reference your WSDL or the describe call for the appropriate names.";
                Field(target, lookup);
                var refs = lookup.getReferenceTo();
                if (refs.Count != 1 || SecurityRuntime.Same(lookup.getName(), "OwnerId")) return;
                target = refs[0].ToString();
                if (!Object(target)) return;
            }
        }

        private static string Extract(string soql, List<(int, string)> subqueries)
        {
            var chars = soql.ToCharArray();
            for (var i = 0; i < chars.Length; i++)
            {
                if (chars[i] != '(' || !Select.IsMatch(soql.Substring(i + 1, global::System.Math.Min(40, soql.Length - i - 1)))) continue;
                var depth = 0;
                var end = i;
                for (; end < chars.Length; end++)
                {
                    if (chars[end] == '(') depth++;
                    else if (chars[end] == ')' && --depth == 0) break;
                }

                subqueries.Add((i, soql.Substring(i + 1, end - i - 1)));
                for (var j = i; j <= end && j < chars.Length; j++) chars[j] = ' ';
                i = end;
            }

            return new string(chars);
        }

        private static IEnumerable<string> Split(string list)
        {
            var depth = 0;
            var start = 0;
            for (var i = 0; i < list.Length; i++)
            {
                if (list[i] == '(') depth++;
                else if (list[i] == ')') depth--;
                else if (list[i] == ',' && depth == 0) { yield return list.Substring(start, i - start); start = i + 1; }
            }

            yield return list.Substring(start);
        }
    }

    internal static DescribeFieldResult Relationship(string target, string name)
    {
        if (!SchemaCatalog.Contains(target)) return null;
        foreach (var token in SchemaCatalog.GetType(target).getDescribe().fields.getMap().Values)
        {
            var field = token.getDescribe();
            if (field.getType() == DisplayType.REFERENCE && SecurityRuntime.Same(field.getRelationshipName(), name)) return field;
        }

        return null;
    }

    // ---------- DML ----------

    internal enum Dml { Insert, Update, Upsert, Delete, Undelete, Merge }

    private static AccessOp Op(Dml dml, SObject record, string externalId)
    {
        switch (dml)
        {
            case Dml.Insert: return AccessOp.Create;
            case Dml.Update or Dml.Merge: return AccessOp.Edit;
            case Dml.Delete or Dml.Undelete: return AccessOp.Delete;
        }

        if (record.Id != null) return AccessOp.Edit;
        var key = KeyName(externalId);
        if (key == null || SecurityRuntime.Same(key, "Id") || record.Peek(key) == null) return AccessOp.Create;
        var value = Convert.ToString(record.Peek(key), global::System.Globalization.CultureInfo.InvariantCulture).Replace("'", "\\'");
        var found = LocalDatabase.QueryHandler?.Invoke($"SELECT Id FROM {record.ApiName} WHERE {key} = '{value}' LIMIT 1", new Map<string, object>());
        return found != null && found.Count > 0 ? AccessOp.Edit : AccessOp.Create;
    }

    private static string KeyName(string externalId) =>
        string.IsNullOrWhiteSpace(externalId) ? null : externalId.Substring(externalId.LastIndexOf('.') + 1);

    private static Database.Error Check(SecurityRuntime.Grant grant, Dml dml, SObject record, string externalId, out bool objectDenied, bool typed = true)
    {
        objectDenied = false;
        if (record == null || !SchemaCatalog.Contains(record.ApiName)) return null;
        var target = SecurityRuntime.Canonical(record.ApiName);
        var op = Op(dml, record, externalId);
        if (!SecurityRuntime.Can(grant, target, op) || (dml == Dml.Merge && !SecurityRuntime.Can(grant, target, AccessOp.Delete)))
        {
            objectDenied = true;
            return Wide17DRefusal(grant, dml, target, Refusal(grant, dml, target, record, new Database.Error
            {
                statusCode = dml switch
                {
                    Dml.Delete => StatusCode.DELETE_FAILED,
                    Dml.Undelete => StatusCode.UNDELETE_FAILED,
                    _ => StatusCode.CANNOT_INSERT_UPDATE_ACTIVATE_ENTITY
                },
                message = $"Access to entity '{target}' denied"
            }, typed));
        }

        if (op == AccessOp.Delete) return null;
        if (CheckParent(grant, dml, target, record) is { } parent) return parent;
        var fields = new List<string>();
        foreach (var name in record.getPopulatedFieldsAsMap().Keys)
        {
            var field = SecurityRuntime.FieldOf(target, name);
            if (field == null || !field.SchemaCreateable) continue;
            if (!SecurityRuntime.HasFieldGrant(grant, target, field, op)) fields.Add(field.getName());
        }

        if (fields.Count == 0) return null;
        return FieldsDenied(target, fields);
    }

    private static DmlException Failure(Dml dml, int index, SObject record, Database.Error error)
    {
        var names = error.getFields();
        var cut = error.message.IndexOf("  fieldNames: ", StringComparison.Ordinal);
        var at = cut < 0 && record.Id != null && !error.message.StartsWith("Access to entity ") ? " with id " + record.Id : "";
        var ex = new DmlException(cut >= 0 ? error.message.Substring(0, cut) : $"{dml} failed. First exception on row {index}{at}; first error: {error.statusCode}, {error.message}: [{string.Join(", ", names)}]");
        ex.AddDmlError(index, record.Id?.ToString(), error);
        if (names.Count > 0)
        {
            ex.Inaccessible = new Map<string, Set<string>>();
            ex.Inaccessible.put(SecurityRuntime.Canonical(record.ApiName), new Set<string>(names));
        }

        return ex;
    }

    // `insert as user` and the other DML statements.
    public static void Statement(Dml dml, IEnumerable<SObject> records, string externalId = null)
    {
        var grant = SecurityRuntime.Current();
        if (grant == null || records == null) return;
        var index = 0;
        foreach (var record in records)
        {
            var error = Check(grant, dml, record, externalId, out var objectDenied, Typed(records));
            if (objectDenied) throw Denied(dml, index, record, error, records.Count());
            if (error != null) { Limits.recordDml(records.Count()); throw Failure(dml, index, record, error); }
            index++;
        }
    }

    public static List<R> Run<R>(Dml dml, List<SObject> records, bool allOrNone, AccessLevel level, Func<List<SObject>, List<R>> run, string externalId = null)
        where R : Database.SaveResult, new()
    {
        if (level != AccessLevel.USER_MODE || records == null || SecurityRuntime.Current() is not { } grant) return run(records);
        using var sharing = SharingRuntime.EnterUser();
        var errors = new Database.Error[records.Count];
        var allowed = new List<SObject>();
        for (var i = 0; i < records.Count; i++)
        {
            errors[i] = Check(grant, dml, records[i], externalId, out var objectDenied, Typed(records));
            if (errors[i] == null) allowed.Add(records[i]);
            else if (allOrNone && objectDenied) throw Denied(dml, i, records[i], errors[i], records.Count);
            else if (allOrNone) { Limits.recordDml(records.Count); throw Failure(dml, i, records[i], errors[i]); }
        }

        if (allowed.Count == records.Count) return run(records);
        var done = allowed.Count > 0 ? run(allowed) : new List<R>();
        if (allowed.Count == 0) Limits.recordDml(records.Count);
        var results = new List<R>();
        var next = 0;
        foreach (var error in errors)
        {
            if (error == null) { results.Add(done[next++]); continue; }
            var failed = new R { success = false };
            failed.errors.add(error);
            results.Add(failed);
        }

        return results;
    }

    // Returns the error to report for a partial merge.
    public static Database.Error Merge(SObject master, AccessLevel level, bool allOrNone = true)
    {
        if (level != AccessLevel.USER_MODE || SecurityRuntime.Current() is not { } grant) return null;
        var error = Check(grant, Dml.Merge, master, null, out var objectDenied);
        if (objectDenied && !allOrNone) return error;
        if (objectDenied) throw new SecurityException($"Access to entity '{SecurityRuntime.Canonical(master.ApiName)}' denied");
        if (error != null) throw Failure(Dml.Merge, 0, master, error);
        return null;
    }
}
