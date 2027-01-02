using System.Text.RegularExpressions;

namespace Apex.System;

// Messages and extra checks of secured SOQL, observed on a live org.
internal static partial class SecurityEnforcement
{
    private const string Insecure = "Insufficient permissions: secure query included inaccessible field";
    private const string FieldHint = " If you are attempting to use a custom field, be sure to append the '__c' after the custom field name. Please reference your WSDL or the describe call for the appropriate names.";
    private const string RelationHint = " If you are attempting to use a custom relationship, be sure to append the '__r' after the custom relationship name. Please reference your WSDL or the describe call for the appropriate names.";
    private static readonly Regex Aggregate = new(@"^\s*(?:COUNT|COUNT_DISTINCT|SUM|AVG|MIN|MAX)\s*\(", I);
    private static readonly Regex StandardFields = new(@"\bFIELDS\s*\(\s*STANDARD\s*\)", I);

    private static int TailRank(string kind) => kind.StartsWith("ORDER") ? 0 : kind.StartsWith("GROUP") ? 1 : kind == "HAVING" ? 2 : 3;

    private sealed partial class QueryCheck
    {
        private bool quiet;
        private bool aggregated;

        private void Deny(string target, string field)
        {
            if (quiet || !user) return;
            var set = denied.get(target);
            if (set == null) denied.put(target, set = new Set<string>());
            set.add(field);
        }

        private void Refuse(string text) => message ??= user ? text : Insecure;

        private void CheckField(string target, DescribeFieldResult field)
        {
            if (SecurityRuntime.HasFieldGrant(grant, target, field, AccessOp.Read)) return;
            if (!SecurityRuntime.HiddenRelation(grant, target, field) && !SecurityRuntime.HiddenLookup(grant, target, field)) Deny(target, field.getName());
            Refuse(aggregated ? $"Invalid field: '{field.getName()}'" : $"No such column '{field.getName()}' on entity '{target}'." + FieldHint);
        }

        private void RunSemiJoin(string soql, string parent)
        {
            var held = quiet;
            quiet = true;
            try { Run(soql, parent, false); }
            finally { quiet = held; }
        }

        // A child relationship is unknown when its object or its lookup is hidden.
        private bool ChildHidden(string parent, string relation, string target)
        {
            if (!SchemaCatalog.Contains(target)) return false;
            var link = SchemaCatalog.GetType(parent).getDescribe().getChildRelationships().FirstOrDefault(c => SecurityRuntime.Same(c.getRelationshipName(), relation));
            var field = link?.getField()?.getDescribe();
            var readable = SecurityRuntime.Can(grant, target, AccessOp.Read);
            if (readable && !(field != null && SecurityRuntime.StrictLookups(grant) && SecurityRuntime.IsGovernedObject(target) && !field.isCustom()
                && !SecurityRuntime.HasFieldGrant(grant, target, field, AccessOp.Read))) return false;
            if (field != null) Deny(target, field.getName());
            Refuse($"Didn't understand relationship '{link?.getRelationshipName() ?? relation}' in FROM part of query call." + RelationHint);
            return true;
        }

        private void CheckItem(string target, string item, string text, string alias)
        {
            if (!user && StandardFields.IsMatch(item) && SecurityRuntime.IsGovernedObject(target))
            {
                foreach (var token in SchemaCatalog.GetType(target).getDescribe().fields.getMap().Values)
                {
                    var field = token.getDescribe();
                    if (!field.isCustom() && !SecurityRuntime.HasFieldGrant(grant, target, field, AccessOp.Read)) { Refuse(Insecure); break; }
                }
            }
            aggregated = user && Aggregate.IsMatch(text);
            Scan(target, text, alias, null);
            aggregated = false;
        }

        // TYPEOF is left unchecked when the user can read none of its operands.
        private bool WalkTypeOf(string target, string relation, string body, string alias)
        {
            var operands = Regex.Matches(body, @"\bWHEN\s+(\w+)\s+THEN\b", I).Select(m => m.Groups[1].Value).Where(SchemaCatalog.Contains).ToList();
            if (operands.Count > 0 && !operands.Any(o => SecurityRuntime.Can(grant, SecurityRuntime.Canonical(o), AccessOp.Read))) return false;
            WalkPath(target, relation, alias);
            return true;
        }

        private bool WhenHidden(string relation, string type)
        {
            if (SecurityRuntime.Can(grant, type, AccessOp.Read)) return false;
            Refuse($"WHEN operand '{type}' is not a valid entity type for polymorphic field '{relation}'");
            return true;
        }

        private void WalkPath(string target, string path, string alias)
        {
            var parts = path.Split('.').ToList();
            if (parts.Count > 1 && (SecurityRuntime.Same(parts[0], alias) || (SecurityRuntime.Same(parts[0], target) && Relationship(target, parts[0]) == null))) parts.RemoveAt(0);
            for (var i = 0; i < parts.Count; i++)
            {
                var field = SecurityRuntime.FieldOf(target, parts[i]);
                if (i == parts.Count - 1 && field != null) { CheckField(target, field); return; }
                var lookup = Relationship(target, parts[i]);
                if (lookup == null) return;
                var relation = lookup.getRelationshipName();
                var refs = lookup.getReferenceTo();
                if (SecurityRuntime.Same(lookup.getName(), "OwnerId"))
                {
                    if (i + 1 < parts.Count && grant.AdminKnown) WalkOwner(parts.Skip(i + 1).ToList());
                    return;
                }
                var next = refs.Count == 1 ? refs[0].ToString() : null;
                var unreachable = next != null && !SecurityRuntime.Can(grant, next, AccessOp.Read);
                if (!SecurityRuntime.HasFieldGrant(grant, target, lookup, AccessOp.Read))
                {
                    if (SecurityRuntime.HiddenRelation(grant, target, lookup) || SecurityRuntime.HiddenLookup(grant, target, lookup))
                    {
                        if (!unreachable || SecurityRuntime.HiddenRelation(grant, target, lookup)) Refuse($"No such relation '{relation}' on entity '{target}'." + FieldHint);
                    }
                    else
                    {
                        Refuse($"No such relation '{relation}' on entity '{target}'." + FieldHint);
                        Deny(target, lookup.getName());
                    }
                }
                if (next == null) return;
                target = next;
                if (unreachable)
                {
                    if (i + 2 == parts.Count && SecurityRuntime.IsGovernedObject(target) && SecurityRuntime.FieldOf(target, parts[i + 1]) is { } leaf) Deny(target, leaf.getName());
                    Refuse($"Didn't understand relationship '{relation}' in field path." + RelationHint);
                    return;
                }
            }
        }

        // Owner paths are checked against User, but the fields they hide are not listed.
        private void WalkOwner(global::System.Collections.Generic.List<string> parts)
        {
            var held = quiet;
            quiet = true;
            try { WalkPath("User", string.Join(".", parts), null); }
            finally { quiet = held; }
        }
    }
}
