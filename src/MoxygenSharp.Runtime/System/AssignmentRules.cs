using System.Text.RegularExpressions;
using System.Xml.Linq;
using GList = System.Collections.Generic.List<Apex.System.AssignmentRuleRuntime.Entry>;

namespace Apex.SObjects
{
    using Apex.System;

    public class AssignmentRule : SObject
    {
        public AssignmentRule() : base("AssignmentRule") { }
        public static Apex.System.SObjectType SObjectType => SchemaCatalog.GetType("AssignmentRule");
        public static Apex.System.SObjectType getSObjectType() => SObjectType;
        public string SobjectType { get => TextField("SobjectType"); set => put("SobjectType", value); }
        public bool Active { get => get("Active") is true; set => put("Active", value); }
    }
}

namespace Apex.System
{
    public static partial class SchemaCatalog
    {
        private static void RegisterAssignmentRule()
        {
            Factories["AssignmentRule"] = () => new Apex.SObjects.AssignmentRule();
            RegisterStandard("AssignmentRule", "01Q", SetupFields("AssignmentRule").Concat(new[]
            {
                Field("AssignmentRule", "Name", DisplayType.STRING),
                Field("AssignmentRule", "SobjectType", DisplayType.PICKLIST),
                Field("AssignmentRule", "Active", DisplayType.BOOLEAN)
            }).ToArray(), Array.Empty<ChildRelationshipDef>());
        }
    }

    public class UnexpectedException : Exception
    {
        public UnexpectedException() { }
        public UnexpectedException(string message) : base(message) { }
        public UnexpectedException(global::System.Exception inner) : base(inner) { }
        public UnexpectedException(string message, global::System.Exception inner) : base(message, inner) { }
    }

    public static partial class DataCompatRuntime
    {
        // OwnerId is declared as a User lookup, but queues own Tasks, Leads and custom records too.
        public static bool IsQueueOwner(SObject record, string field) =>
            UserQuery && record != null && string.Equals(field, "OwnerId", StringComparison.OrdinalIgnoreCase)
            && AsId(record.GetStoredField("OwnerId"))?.to15().StartsWith("00G", StringComparison.Ordinal) == true;
    }

    // Case and Lead assignment rules from assignmentRules metadata. Apex DML runs
    // them only when DMLOptions.assignmentRuleHeader asks for it.
    public static class AssignmentRuleRuntime
    {
        internal sealed class Rule
        {
            public ID Id;
            public string ObjectName, Name;
            public bool Active;
            public GList Entries = new();
        }

        internal sealed class Entry
        {
            public string AssignedTo, AssignedToType, Formula, BooleanFilter;
            public (string Field, string Operation, string Value)[] Items;
            public FormulaDefinition Compiled;
            public bool Built;
        }

        private static readonly global::System.Collections.Generic.List<Rule> Rules = new();
        private static readonly Dictionary<string, (string Owner, string Type)> DefaultOwners = new(StringComparer.OrdinalIgnoreCase);

        private static IEnumerable<XElement> Children(XElement e, string name) => e.Elements().Where(c => c.Name.LocalName == name);
        private static string Read(XElement e, string name) => Children(e, name).FirstOrDefault()?.Value.Trim() is { Length: > 0 } v ? v : null;
        private static bool Is(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        private static string Canonical(string name) => Is(name, "Case") ? "Case" : Is(name, "Lead") ? "Lead" : null;

        public static void Register(string objectName, string xml)
        {
            var type = Canonical(objectName);
            if (type == null) return;
            Rules.RemoveAll(r => r.ObjectName == type);
            foreach (var element in Children(XElement.Parse(xml), "assignmentRule"))
            {
                var rule = new Rule
                {
                    ObjectName = type,
                    Name = Uri.UnescapeDataString(Read(element, "fullName") ?? ""),
                    Active = Is(Read(element, "active"), "true")
                };
                foreach (var e in Children(element, "ruleEntry"))
                {
                    rule.Entries.Add(new Entry
                    {
                        AssignedTo = Read(e, "assignedTo"),
                        AssignedToType = Read(e, "assignedToType") ?? "User",
                        Formula = Read(e, "formula"),
                        BooleanFilter = Read(e, "booleanFilter"),
                        Items = Children(e, "criteriaItems").Select(c => (Read(c, "field"), Read(c, "operation"), Read(c, "value"))).ToArray()
                    });
                }
                Rules.Add(rule);
            }
            Rules.Sort((a, b) => string.CompareOrdinal(a.ObjectName + "." + a.Name, b.ObjectName + "." + b.Name));
            for (var i = 0; i < Rules.Count; i++) Rules[i].Id = ID.valueOf("01QASR" + (i + 1).ToString("000000000"));
        }

        // Case.settings and LeadConfig.settings name the owner used when no entry matches.
        public static void RegisterSettings(string name, string xml)
        {
            var root = XElement.Parse(xml);
            if (Is(name, "Case") && Read(root, "defaultCaseOwner") is { } caseOwner)
                DefaultOwners["Case"] = (caseOwner, Read(root, "defaultCaseOwnerType") ?? "User");
            else if (Is(name, "LeadConfig") && Read(root, "defaultLeadOwner") is { } leadOwner)
                DefaultOwners["Lead"] = (leadOwner, Read(root, "defaultLeadOwnerType") ?? (leadOwner.Contains('@') ? "User" : "Queue"));
        }

        internal static void Prepare(string soql)
        {
            if (Rules.Count == 0 || soql.IndexOf("AssignmentRule", StringComparison.OrdinalIgnoreCase) < 0) return;
            if (!Is(DataCompatRuntime.FromObject(soql), "AssignmentRule") || CorpusApiRuntime.Stored(Rules[0].Id) != null) return;
            var now = Datetime.now();
            var user = UserInfo.getUserId();
            foreach (var rule in Rules)
            {
                var row = new Apex.SObjects.AssignmentRule { Id = rule.Id, Name = rule.Name, SobjectType = rule.ObjectName, Active = rule.Active };
                row.put("CreatedDate", now);
                row.put("CreatedById", user);
                row.put("LastModifiedDate", now);
                row.put("LastModifiedById", user);
                row.put("SystemModstamp", now);
                LocalDatabase.StoreHandler(row);
            }
        }

        private static Database.AssignmentRuleHeader Header(SObject record) =>
            record?.ApiName is "Case" or "Lead" ? record.getOptions()?.assignmentRuleHeader : null;

        // Validates the headers of one statement and reports whether any rule applies.
        internal static bool Requested(List<SObject> records)
        {
            var any = false;
            foreach (var record in records)
            {
                var header = record?.getOptions()?.assignmentRuleHeader;
                if (header == null) continue;
                var applies = Header(record) != null;
                var useDefault = header.useDefaultRule ?? false;
                var id = header.assignmentRuleId;
                if (string.IsNullOrEmpty(id))
                {
                    any |= applies && useDefault && Rules.Count > 0;
                    continue;
                }
                if (useDefault) throw new UnexpectedException("Cannot specify both useDefaultRule=true and a specific assignmentRuleId in the AssignmentRule Header");
                if (!Regex.IsMatch(id, "^[A-Za-z0-9]{15}([A-Za-z0-9]{3})?$")) throw new UnexpectedException("bad id " + id);
                any |= applies && Rules.Count > 0;
            }
            return any;
        }

        private static Rule Select(SObject record)
        {
            var header = Header(record);
            if (header == null) return null;
            var candidates = Rules.Where(r => r.ObjectName == record.ApiName);
            if (header.useDefaultRule ?? false) return candidates.FirstOrDefault(r => r.Active);
            var id = header.assignmentRuleId;
            // An explicit Id runs that rule even when it is inactive.
            return string.IsNullOrEmpty(id) || id.Length < 15 ? null : candidates.FirstOrDefault(r => r.Id.to15() == id.Substring(0, 15));
        }

        // Returns the owner the requested rule picks, or null to keep the current one.
        internal static ID Assign(SObject incoming, SObject stored, SObject prior)
        {
            var rule = Select(incoming);
            if (rule == null || stored == null) return null;
            for (var i = 0; i < rule.Entries.Count; i++)
            {
                var entry = rule.Entries[i];
                if (!Matches(rule, entry, i, stored, prior)) continue;
                if (entry.AssignedTo == null) return null;
                return Resolve(entry.AssignedTo, entry.AssignedToType);
            }
            // Without a matching entry the org's default owner takes over. When the
            // project does not name a known one, the running user stands in for it.
            var fallback = DefaultOwners.TryGetValue(rule.ObjectName, out var configured) ? Resolve(configured.Owner, configured.Type) : null;
            return fallback ?? UserInfo.getUserId();
        }

        private static bool Matches(Rule rule, Entry entry, int index, SObject stored, SObject prior)
        {
            if (entry.Formula == null && entry.Items.Length == 0) return true;
            if (!entry.Built)
            {
                entry.Built = true;
                var formula = entry.Formula ?? FormulaRuntime.CriteriaFormula(rule.ObjectName, entry.Items, entry.BooleanFilter);
                if (formula != null) entry.Compiled = FormulaRuntime.CompileValidation(rule.ObjectName, "assignment:" + rule.Name + "." + index, formula);
            }
            return FormulaRuntime.ValidationFails(entry.Compiled, stored, prior);
        }

        private static ID Resolve(string name, string type)
        {
            if (Is(type, "Queue"))
            {
                RecipesCompat.Prepare("FROM Group");
                var queues = CorpusApiRuntime.All("Group").Where(g => Is(g.GetStoredField("Type") as string, "Queue")).ToArray();
                return (queues.FirstOrDefault(g => Is(g.GetStoredField("DeveloperName") as string, name)) ?? queues.FirstOrDefault(g => Is(g.Name, name)))?.Id;
            }
            if (!Is(type, "User")) return null;
            if (Is(UserInfo.getUserName(), name)) return UserInfo.getUserId();
            return CorpusApiRuntime.All("User").FirstOrDefault(u => Is(u.GetStoredField("Username") as string, name))?.Id;
        }
    }

    public static partial class TriggerDispatcher
    {
        // Assignment rules run after the after-triggers. The record is then saved
        // again, which fires the before and after update triggers once more.
        private static void RunAssignmentRules(Row[] rows, bool allOrNone)
        {
            foreach (var group in rows.GroupBy(r => r.Record.ApiName))
            {
                var changed = new List<SObject>();
                var sources = new global::System.Collections.Generic.List<Row>();
                foreach (var row in group)
                {
                    if (row.Record.getOptions() == null) continue;
                    var id = row.Record.Id ?? row.Result.getId();
                    var stored = Find(id);
                    var owner = AssignmentRuleRuntime.Assign(row.Record, stored, row.Old);
                    if (owner == null) continue;
                    var patch = SchemaCatalog.NewSObject(group.Key);
                    patch.Id = id;
                    patch.PutInternal("OwnerId", owner);
                    changed.add(patch);
                    sources.Add(row);
                }
                if (changed.Count == 0) continue;
                var results = Database.UpdateWithoutLimits(changed, allOrNone);
                for (var i = 0; i < results.Count; i++)
                    if (!results[i].isSuccess()) sources[i].Record.AddTriggerErrors(results[i].getErrors());
            }
        }
    }
}
