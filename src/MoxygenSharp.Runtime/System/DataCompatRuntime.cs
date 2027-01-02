using System.Text.RegularExpressions;

namespace Apex.System;

// Salesforce data semantics layered over the Moxygen store for user DML and SOQL.
public static partial class DataCompatRuntime
{
    // Store access supplied by the Moxygen bootstrap.
    public static Func<IEnumerable<KeyValuePair<string, IEnumerable<SObject>>>> StoreHandler { get; set; }
    public static Action<SObject, bool> SetDeletedHandler { get; set; }

    public static bool IncludeDeleted { get; set; }
    public static bool UserQuery { get; set; }

    // MIN and MAX also accept date, datetime, and string fields.
    public static bool AllowsExtremum(string function) => UserQuery && function?.ToLowerInvariant() is "min" or "max";

    public static bool IsNonNumeric(object value) => UserQuery && value is string or Date or Datetime or ID;

    public static object Extremum(object current, object value, bool max)
    {
        current = ApexBoxing.Unbox(current);
        value = ApexBoxing.Unbox(value);
        if (current == null) return value;
        var order = current is Date d && value is Date e ? d.CompareTo(e)
            : current is Datetime t && value is Datetime u ? t.CompareTo(u)
            : string.Compare(Convert.ToString(current), Convert.ToString(value), StringComparison.OrdinalIgnoreCase);
        return (max ? order < 0 : order > 0) ? value : current;
    }

    private static Dictionary<ID, List<ID>> cascaded = new();

    public static void Reset()
    {
        cascaded = new();
        emptied = new();
        RelationshipDml.Reset();
        IncludeDeleted = false;
    }

    public static object Snapshot() => (new Dictionary<ID, List<ID>>(cascaded), (object)new EmptiedState(new HashSet<ID>(emptied), RelationshipDml.Snapshot()));

    public static void Restore(object snapshot)
    {
        if (snapshot is (Dictionary<ID, List<ID>> saved, EmptiedState state)) { emptied = new HashSet<ID>(state.Emptied); var lookups = state.Lookups; cascaded = new Dictionary<ID, List<ID>>(saved); RelationshipDml.Restore(lookups); }
    }

    // ---------- Required standard fields ----------

    private static readonly Dictionary<string, string[]> Required = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Account"] = new[] { "Name" },
        ["Contact"] = new[] { "LastName" },
        ["Lead"] = new[] { "LastName", "Company" },
        ["Opportunity"] = new[] { "Name", "StageName", "CloseDate" },
        ["Campaign"] = new[] { "Name" },
        ["Product2"] = new[] { "Name" },
        ["Pricebook2"] = new[] { "Name" },
        ["PricebookEntry"] = new[] { "Pricebook2Id", "Product2Id", "UnitPrice" },
        ["OpportunityLineItem"] = new[] { "OpportunityId", "Quantity" },
        ["OpportunityContactRole"] = new[] { "OpportunityId", "ContactId" },
        ["CampaignMember"] = new[] { "CampaignId" },
        ["Asset"] = new[] { "Name" },
        ["Contract"] = new[] { "AccountId" },
        ["Order"] = new[] { "AccountId", "EffectiveDate", "Status" },
        ["OrderItem"] = new[] { "OrderId", "Quantity" },
        ["Quote"] = new[] { "Name", "OpportunityId" },
        ["QuoteLineItem"] = new[] { "QuoteId", "Quantity" },
        ["CaseComment"] = new[] { "ParentId" },
        ["Note"] = new[] { "ParentId", "Title" },
        ["Attachment"] = new[] { "ParentId", "Name", "Body" },
        ["Group"] = new[] { "Name" },
        ["Entitlement"] = new[] { "Name", "AccountId" },
        ["ServiceContract"] = new[] { "Name" },
    };

    internal static bool HasRequired(SObject record) => record?.ApiName != null && (
        Required.ContainsKey(record.ApiName)
        || record.HasJsonIds
        || record.ApiName == "PermissionSet"
        || record.ApiName == "Contact" && record.GetStoredField("ReportsToId") != null
        || RelationshipDml.HasMasters(record)
        || StandardRecordDefaults.Checked(record)
        || StandardRecordDefaults.CheckedMore(record)
        || StandardRecordDefaults.CheckedRanges(record)
        || StandardRecordDefaults.CheckedNeeds(record)
        || DuplicateRuleRuntime.IsSetData(record)
        || RecipesCompat.ChecksFiles(record)
        || RecipesCompat.ChecksFileRules(record)
        || StandardRecordDefaults.CheckAssignment(record, true) != null
        || StandardRecordDefaults.MayFailReferences(record)
        || Wide24BDml.MayFail(record)
        || StandardRecordDefaults.MayLackOwner(record)
        || record.ApiName == "PermissionSetAssignment");

    internal static Database.Error CheckRequired(SObject record, bool inserting) =>
        StandardRecordDefaults.Ranked(record, inserting, FirstFailure(record, inserting));

    private static Database.Error FirstFailure(SObject record, bool inserting) =>
        (record is { HasJsonIds: true } ? record.MalformedJsonId() : null) ??
        StandardRecordDefaults.CheckFirst(record, inserting)
        ?? StandardRecordDefaults.CheckNeeds(record, inserting)
        ?? Wide22BDml.Reword(record, inserting, CheckCore(record, inserting))
        ?? DuplicateRuleRuntime.CheckSetData(record, inserting)
        ?? StandardRecordDefaults.CheckOrgRules(record, inserting)
        ?? StandardRecordDefaults.CheckMore(record, inserting)
        ?? StandardRecordDefaults.CheckRanges(record, inserting)
        ?? StandardRecordDefaults.CheckOwnerType(record, inserting)
        ?? RecipesCompat.CheckFile(record, inserting)
        ?? RecipesCompat.CheckFileRules(record, inserting)
        ?? StandardRecordDefaults.CheckReferences(record, inserting)
        ?? Wide24BDml.Check(record, inserting)
        ?? StandardRecordDefaults.CheckPermissionNeeds(record, inserting)
        ?? StandardRecordDefaults.CheckOwnerExists(record, inserting);

    private static Database.Error CheckCore(SObject record, bool inserting)
    {
        if (RelationshipDml.CheckMasters(record, inserting) is { } master) return master;
        if (record != null && StandardRecordDefaults.CheckAssignment(record, inserting) is { } gone) return gone;
        if (record?.ApiName == null || !Required.ContainsKey(record.ApiName) || (inserting && record.Id != null)) return null;
        if (!inserting && (record.Id == null || Stored(record.Id) == null)) return null;
        if (inserting) RecordTypeCatalog.MarkPersonAccount(record);
        var fields = SchemaCatalog.GetType(record.ApiName).getDescribe().fields.getMap();
        var missing = new List<string>();
        foreach (var name in Required[record.ApiName])
        {
            if (fields.get(name) == null || (!inserting && !record.isSet(name))) continue;
            if (!IsBlank(record.GetStoredField(name))) continue;
            if (inserting && name == "UnitPrice" && record.GetStoredField("UseStandardPrice") is true) continue;
            // Person accounts are named through LastName.
            if (name == "Name" && record.ApiName == "Account" && !IsBlank(record.GetStoredField("LastName"))) continue;
            missing.add(name);
        }

        if (missing.Count == 0) return FieldConstraints.InvalidStandardEmail(record, inserting) ?? StandardRecordDefaults.Check(record, inserting);
        var error = new Database.Error
        {
            statusCode = StatusCode.REQUIRED_FIELD_MISSING,
            message = "Required fields are missing: [" + string.Join(", ", missing) + "]"
        };
        foreach (var name in missing) error.AddField(name);
        return error;
    }

    private static bool IsBlank(object value) => value == null || (value is string text && string.IsNullOrWhiteSpace(text));

    private static SObject Stored(ID id)
    {
        if (id == null) return null;
        try { return LocalDatabase.GetById(id); }
        catch (global::System.Exception) { return null; }
    }

    // ---------- Compound names and audit fields ----------

    private static readonly HashSet<string> PersonObjects = new(StringComparer.OrdinalIgnoreCase) { "Contact", "Lead", "User", "Individual" };

    internal static List<T> AfterSave<T>(List<SObject> records, List<T> results, bool updating) where T : Database.SaveResult
    {
        if (!updating) StandardRecordDefaults.FixInsertErrors(results);
        if (records == null || results == null || results.Count != records.Count) return results;
        for (var i = 0; i < records.Count; i++)
        {
            var record = records[i];
            if (record == null || results[i] == null || !results[i].isSuccess()) continue;
            CorpusApiRuntime.AfterSave(record, results[i].getId());
            if (record.ApiName is "OpportunityLineItem" or "QuoteLineItem" or "OrderItem" && Stored(record.Id ?? results[i].getId()) is { } line)
                DeriveLinePrices(record, line, updating);
            var person = PersonObjects.Contains(record.ApiName);
            var stored = RecipesCompat.SavedRow(record, record.Id ?? results[i].getId(), Stored(record.Id ?? results[i].getId()));
            if (stored == null) continue;
            stored.NullBlankFields();
            StandardRecordDefaults.Normalize(stored);
            stored.NormalizeSaved(record);
            stored.OrderMultiSelects(record);
            stored.DropMilliseconds();
            if (!updating) { Wide4ADefaults.Apply(stored); Wide6ECompat.AfterInsert(stored); DuplicateRuleRuntime.AfterInsert(stored); RecipesCompat.PermissionSetDefaults(stored); }
            if (updating) Wide16CSettings.Wide23DAfterUpdate(record, stored);
            Wide4ADefaults.Derive(stored);
            RecordTypeCatalog.MarkPersonAccount(stored);
            RecipesCompat.AfterFileSave(record, stored, updating);
            RecipesCompat.SyncNote(stored);
            Wide4DValues.TaskClosed(stored);
            if (!updating) Wide4DValues.CaseAccount(stored);
            StandardRecordDefaults.AfterSave(record, stored, updating);
            StandardRecordDefaults.AfterOrgSave(stored, updating);
            StandardRecordDefaults.AfterMoreSave(stored, updating);
            StandardRecordDefaults.AfterRangeSave(record, stored, updating);
            StandardRecordDefaults.AfterNeedsSave(stored, updating);
            if (!person && !updating) continue;
            if (updating && stored.GetStoredField("LastModifiedDate") is { } modified) stored.put("SystemModstamp", modified);
            if (!person) continue;
            var touched = record.isSet("FirstName") || record.isSet("LastName") || record.isSet("MiddleName") || record.isSet("Suffix");
            if (updating && !touched) continue;
            var last = Convert.ToString(stored.GetStoredField("LastName"));
            if (string.IsNullOrWhiteSpace(last)) continue;
            var parts = new[] { "FirstName", "MiddleName", "LastName", "Suffix" }
                .Select(part => Convert.ToString(stored.GetStoredField(part))?.Trim())
                .Where(part => !string.IsNullOrEmpty(part));
            stored.put("Name", string.Join(" ", parts));
        }

        OrderDerived.AfterSave(records, results, updating);
        StandardRecordDefaults.Refresh(StandardRecordDefaults.Parents(records));
        return results;
    }

    // ---------- Cascade delete ----------

    // Child object -> lookup fields whose parent deletion cascades.
    private static readonly Dictionary<string, string[]> StandardCascade = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Contact"] = new[] { "AccountId" },
        ["Opportunity"] = new[] { "AccountId" },
        ["Case"] = new[] { "AccountId" },
        ["Contract"] = new[] { "AccountId" },
        ["Asset"] = new[] { "AccountId", "ContactId" },
        ["Task"] = new[] { "WhatId", "WhoId" },
        ["Event"] = new[] { "WhatId", "WhoId" },
        ["TaskRelation"] = new[] { "TaskId", "RelationId" },
        ["EventRelation"] = new[] { "EventId", "RelationId" },
        ["Note"] = new[] { "ParentId" },
        ["DuplicateRecordItem"] = new[] { "DuplicateRecordSetId" },
        ["Attachment"] = new[] { "ParentId" },
        ["FeedItem"] = new[] { "ParentId" },
        ["FeedComment"] = new[] { "FeedItemId" },
        ["ContentDocumentLink"] = new[] { "ContentDocumentId", "LinkedEntityId" },
        ["ContentDistribution"] = new[] { "ContentDocumentId" },
        ["TopicAssignment"] = new[] { "TopicId", "EntityId" },
        ["OpportunityLineItem"] = new[] { "OpportunityId" },
        ["OpportunityContactRole"] = new[] { "OpportunityId", "ContactId" },
        ["OpportunityTeamMember"] = new[] { "OpportunityId" },
        ["OpportunityCompetitor"] = new[] { "OpportunityId" },
        ["OpportunityHistory"] = new[] { "OpportunityId" },
        ["AccountContactRelation"] = new[] { "AccountId", "ContactId" },
        ["AccountContactRole"] = new[] { "AccountId", "ContactId" },
        ["AccountTeamMember"] = new[] { "AccountId" },
        ["Partner"] = new[] { "AccountFromId", "AccountToId", "OpportunityId" },
        ["CaseComment"] = new[] { "ParentId" },
        ["CaseContactRole"] = new[] { "CasesId", "ContactId" },
        ["CaseTeamMember"] = new[] { "ParentId" },
        ["EmailMessage"] = new[] { "ParentId" },
        ["CampaignMember"] = new[] { "CampaignId", "LeadId", "ContactId" },
        ["CampaignMemberStatus"] = new[] { "CampaignId" },
        ["PricebookEntry"] = new[] { "Pricebook2Id", "Product2Id" },
        ["Order"] = new[] { "AccountId", "ContractId" },
        ["EntitySubscription"] = new[] { "ParentId" },
        ["OrderItem"] = new[] { "OrderId" },
        ["Quote"] = new[] { "OpportunityId" },
        ["QuoteLineItem"] = new[] { "QuoteId" },
        ["QuoteDocument"] = new[] { "QuoteId" },
        ["ContractLineItem"] = new[] { "ServiceContractId" },
        ["AssetRelationship"] = new[] { "AssetId", "RelatedAssetId" },
        ["GroupMember"] = new[] { "GroupId", "UserOrGroupId" },
        ["PermissionSetAssignment"] = new[] { "PermissionSetId" },
        ["SetupEntityAccess"] = new[] { "ParentId" },
    };

    public static bool IsStandardCascade(string child, string field) =>
        child != null && field != null && StandardCascade.TryGetValue(child, out var fields) && fields.Contains(field, StringComparer.OrdinalIgnoreCase);

    private static List<string> CascadeFields(string child)
    {
        var fields = new List<string>();
        if (StandardCascade.TryGetValue(child, out var standard)) fields.AddRange(standard);
        if (Wide9BCompat.CascadeField(child) is { } extra) fields.add(extra);
        if (!SchemaCatalog.Contains(child)) return fields;
        foreach (var token in SchemaCatalog.GetType(child).getDescribe().fields.getMap().Values)
        {
            var field = token.getDescribe();
            if (field.InternalCascade && !fields.Contains(field.getName())) fields.add(field.getName());
        }

        return fields;
    }

    internal static List<Database.DeleteResult> Delete(List<SObject> records, bool allOrNone)
    {
        var orders = OrderDerived.Parents(records);
        var parents = StandardRecordDefaults.Parents(records);
        var sets = DuplicateRuleRuntime.SetsOf(records);
        var results = DeleteWithEffects(records, allOrNone);
        DuplicateRuleRuntime.Recount(sets);
        if (results != null && results.Any(x => x != null && x.isSuccess())) StandardRecordDefaults.Refresh(parents);
        OrderDerived.Refresh(orders);
        RecipesCompat.SyncNoteDeletion();
        return results;
    }

    private static List<Database.DeleteResult> DeleteCascade(List<SObject> records, bool allOrNone)
    {
        var results = LocalDatabase.DeleteHandler(records, allOrNone);
        if (StoreHandler == null || SetDeletedHandler == null || results == null) return results;
        var roots = results.Where(r => r != null && r.isSuccess() && r.getId() != null).Select(r => r.getId()).ToList();
        if (roots.Count == 0) return results;

        Dictionary<ID, List<SObject>> children = null;
        foreach (var table in StoreHandler())
        {
            var fields = CascadeFields(table.Key);
            if (fields.Count == 0) continue;
            foreach (var row in table.Value)
            {
                if (row == null || row.IsDeleted) continue;
                foreach (var field in fields)
                {
                    var parent = AsId(row.GetStoredField(field));
                    if (parent == null || Outlives(row, field)) continue;
                    children ??= new Dictionary<ID, List<SObject>>();
                    if (!children.TryGetValue(parent, out var list)) children[parent] = list = new List<SObject>();
                    list.add(row);
                }
            }
        }

        foreach (var root in roots)
        {
            cascaded.Remove(root);
            if (children == null) continue;
            var removed = new List<ID>();
            var seen = new HashSet<ID> { root };
            var queue = new Queue<ID>();
            queue.Enqueue(root);
            while (queue.Count > 0)
            {
                if (!children.TryGetValue(queue.Dequeue(), out var list)) continue;
                foreach (var child in list)
                {
                    if (!seen.Add(child.Id) || Stored(child.Id)?.IsDeleted == true) continue;
                    SetDeletedHandler(child, true);
                    removed.add(child.Id);
                    queue.Enqueue(child.Id);
                }
            }

            if (removed.Count > 0) cascaded[root] = removed;
        }

        return results;
    }

    internal static List<Database.UndeleteResult> Undelete(List<SObject> records, bool allOrNone) { var r = UndeleteWithEffects(records, allOrNone); RecipesCompat.SyncNoteDeletion(); return r; }

    private static List<Database.UndeleteResult> UndeleteCascade(List<SObject> records, bool allOrNone)
    {
        var results = UndeleteFromBin(records, allOrNone);
        if (SetDeletedHandler == null || results == null) return results;
        foreach (var result in results)
        {
            if (result == null || !result.isSuccess() || result.getId() == null) continue;
            if (!cascaded.Remove(result.getId(), out var removed)) continue;
            foreach (var id in removed)
            {
                var child = Stored(id);
                if (child != null && child.IsDeleted) SetDeletedHandler(child, false);
            }
        }

        return results;
    }

    internal static ID AsId(object value)
    {
        if (value is ID id) return id.to15().Length == 0 ? null : id;
        return value is string text && text.Length is 15 or 18 ? ID.valueOf(text) : null;
    }

    // ---------- SOQL shape ----------

    private static readonly Regex AllRows = new(@"(?:\s+|(?<=['\)]))ALL\s+ROWS\s*;?\s*$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex AggregateCall = new(@"(?<![\w\.])(COUNT_DISTINCT|COUNT|SUM|AVG|MIN|MAX|GROUPING)\s*\(", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex GroupBy = new(@"\bGROUP\s+BY\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex From = new(@"\bFROM\s+(\w+)", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    internal static readonly Regex Bind = new(@"(?<!\d)\s*:\s*([A-Za-z_]\w*(?:\s*\.\s*[A-Za-z_]\w*)*)", RegexOptions.Compiled);

    public static string Mask(string soql)
    {
        if (soql == null || soql.IndexOf('\'') < 0) return soql;
        return Regex.Replace(soql, @"'(?:\\.|[^'\\])*'", m => "'" + new string(' ', m.Length - 2) + "'");
    }

    public static string StripAllRows(string soql, out bool allRows)
    {
        allRows = false;
        if (soql == null || soql.IndexOf("rows", StringComparison.OrdinalIgnoreCase) < 0) return soql;
        var m = AllRows.Match(Mask(soql));
        if (!m.Success) return soql;
        allRows = true;
        return soql.Substring(0, m.Index);
    }

    // Top-level text of the query with parenthesized subqueries blanked.
    private static string TopLevel(string soql)
    {
        var chars = Mask(soql).ToCharArray();
        var depth = 0;
        var subquery = -1;
        for (var i = 0; i < chars.Length; i++)
        {
            if (chars[i] == '(')
            {
                depth++;
                if (subquery < 0 && Regex.IsMatch(new string(chars, i + 1, global::System.Math.Min(20, chars.Length - i - 1)), @"^\s*select\b", RegexOptions.IgnoreCase)) subquery = depth;
            }
            else if (chars[i] == ')')
            {
                if (depth == subquery) subquery = -1;
                depth--;
            }
            else if (subquery >= 0) chars[i] = ' ';
        }

        return new string(chars);
    }

    public static string FromObject(string soql)
    {
        if (soql == null) return null;
        var m = From.Match(TopLevel(soql));
        return m.Success ? m.Groups[1].Value : null;
    }

    public static bool IsAggregate(string soql)
    {
        if (string.IsNullOrEmpty(soql)) return false;
        var top = TopLevel(soql);
        var from = From.Match(top);
        if (!from.Success) return false;
        var select = top.Substring(0, from.Index);
        if (Regex.IsMatch(select, @"^\s*select\s+count\s*\(\s*\)\s*$", RegexOptions.IgnoreCase)) return false;
        return AggregateCall.IsMatch(select) || GroupBy.IsMatch(top, from.Index);
    }

    // An ungrouped aggregate over no rows still yields one row in Salesforce.
    public static List<AggregateResult> FillEmptyAggregate(string soql, List<AggregateResult> results)
    {
        if (results.Count > 0 || string.IsNullOrEmpty(soql)) return results;
        var top = TopLevel(soql);
        var from = From.Match(top);
        if (!from.Success || GroupBy.IsMatch(top, from.Index)) return results;
        var select = Regex.Replace(top.Substring(0, from.Index), @"^\s*select\s+", "", RegexOptions.IgnoreCase);
        var row = new AggregateResult();
        var index = 0;
        var any = false;
        foreach (var item in select.Split(','))
        {
            var m = Regex.Match(item, @"^\s*(\w+)\s*\(.*\)\s*(\w+)?\s*$", RegexOptions.Singleline);
            if (!m.Success) continue;
            var alias = m.Groups[2].Success ? m.Groups[2].Value : "expr" + index++;
            row.put(alias, m.Groups[1].Value.StartsWith("count", StringComparison.OrdinalIgnoreCase) ? 0 : null);
            any = true;
        }

        if (any) results.add(row);
        return results;
    }
}
