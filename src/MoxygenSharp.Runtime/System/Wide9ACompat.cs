using System.Text;

namespace Apex.System;

internal static partial class Wide9ACompat
{
    // Quote lines have no writable total, so a changed quantity or discount reprices them.
    internal static bool KeepsUnitPrice(SObject line) => line.ApiName == "QuoteLineItem";

    // The formula parser rejects the other quote character inside a literal unless it is escaped.
    internal static string EscapeInnerQuotes(string formula)
    {
        if (string.IsNullOrEmpty(formula) || formula.IndexOf('"') < 0 || formula.IndexOf('\'') < 0) return formula;
        var output = new StringBuilder(formula.Length + 8);
        var quote = '\0';
        for (var i = 0; i < formula.Length; i++)
        {
            var c = formula[i];
            if (quote == '\0')
            {
                if (c == '/' && i + 1 < formula.Length && formula[i + 1] == '*')
                {
                    var end = formula.IndexOf("*/", i + 2, StringComparison.Ordinal);
                    end = end < 0 ? formula.Length - 1 : end + 1;
                    output.Append(formula, i, end - i + 1);
                    i = end;
                    continue;
                }

                if (c is '"' or '\'') quote = c;
            }
            else if (c == '\\' && i + 1 < formula.Length)
            {
                output.Append(c).Append(formula[++i]);
                continue;
            }
            else if (c == quote) quote = '\0';
            else if (c is '"' or '\'') output.Append('\\');
            output.Append(c);
        }

        return output.ToString();
    }
}

public static partial class ApexDatetimeParse
{
    // Only the String overload rejects null; the Object overload returns it.
    public static Datetime Local(string value) => Parse(value, true);
}

public static partial class EventBusRuntime
{
    // Outside a delivery the platform hands out an empty context.
    internal static EventBus.TriggerContext Idle() => new() { Batch = Array.Empty<SObject>() };

    // Apex called from an event-triggered flow sees a trigger context. In tests a
    // failing flow rolls back its work and leaves the publisher alone.
    internal static void RunFlow(SObject item, Action run)
    {
        var outer = Current;
        var savepoint = Mark();
        Current = new EventBus.TriggerContext { Batch = new[] { item } };
        try
        {
            run();
        }
        catch (global::System.Exception error) when (Test.Running && error is not LimitException && !Wide6DCompat.IsAssertion(error))
        {
            Restore(savepoint);
        }
        finally
        {
            Current = outer;
        }
    }
}

public partial class Database
{
    // An all-or-none upsert that both inserts and updates is undone as a whole.
    private static List<UpsertResult> AtomicUpsert(List<SObject> records, bool allOrNone, Func<List<UpsertResult>> save)
    {
        if (!allOrNone || records.Count < 2 || !records.Any(r => r != null && r.Id == null) || !records.Any(r => r?.Id != null)) return save();
        var savepoint = InternalSavepoint();
        try { return save(); }
        catch (DmlException)
        {
            InternalRollback(savepoint);
            throw;
        }
    }
}

// Quote totals follow from their lines, and a synced quote drives its opportunity's lines.
internal static partial class StandardRecordDefaults
{
    private static decimal Num(SObject r, string f) => GeneratedFieldAccess.Number(r.GetStoredField(f)) ?? 0m;

    private static void QuoteSaved(SObject record, SObject r, bool updating)
    {
        switch (r.ApiName)
        {
            case "Quote":
                if (!updating)
                {
                    Fill(r, "Subtotal", 0m); Fill(r, "TotalPrice", 0m); Fill(r, "Discount", 0m); Fill(r, "LineItemCount", 0);
                    if (Ref(r, "OpportunityId") is { } owner) Fill(r, "AccountId", owner.GetStoredField("AccountId"));
                }

                Put(r, "GrandTotal", Num(r, "TotalPrice") + Num(r, "Tax") + Num(r, "ShippingHandling"));
                break;
            case "QuoteLineItem":
                if (GeneratedFieldAccess.Number(r.GetStoredField("UnitPrice")) is { } unit && GeneratedFieldAccess.Number(r.GetStoredField("Quantity")) is { } q)
                    Put(r, "Subtotal", unit * q);
                break;
            case "Opportunity" when updating && record.isSet("SyncedQuoteId"):
                SyncQuote(r);
                break;
        }
    }

    private static void RefreshQuote(SObject quote, List<SObject> lines)
    {
        var subtotal = lines.Sum(l => Num(l, "Subtotal"));
        var total = lines.Sum(l => Num(l, "TotalPrice"));
        Put(quote, "Subtotal", subtotal);
        Put(quote, "TotalPrice", total);
        Put(quote, "GrandTotal", total + Num(quote, "Tax") + Num(quote, "ShippingHandling"));
        Put(quote, "Discount", subtotal == 0m ? 0m : global::System.Math.Round((subtotal - total) / subtotal * 100m, 2));
        Put(quote, "LineItemCount", lines.Count);
        if (Ref(quote, "OpportunityId") is { } owner && Is(owner.GetStoredField("SyncedQuoteId"), quote.Id)) SyncQuote(owner);
    }

    private static readonly string[] SyncedFields = { "PricebookEntryId", "Product2Id", "Quantity", "UnitPrice", "Discount", "ListPrice", "TotalPrice", "ServiceDate", "Description", "SortOrder" };

    private static void SyncQuote(SObject opportunity)
    {
        if (Ref(opportunity, "SyncedQuoteId") is not { } quote || !Is(quote.GetStoredField("OpportunityId"), opportunity.Id)) return;
        var lines = CorpusApiRuntime.All("QuoteLineItem").Where(l => Is(l.GetStoredField("QuoteId"), quote.Id)).ToArray();
        var existing = CorpusApiRuntime.All("OpportunityLineItem").Where(l => Is(l.GetStoredField("OpportunityId"), opportunity.Id)).ToArray();
        var kept = new HashSet<string>();
        foreach (var line in lines)
        {
            var twin = existing.FirstOrDefault(e => Is(line.GetStoredField("OpportunityLineItemId"), e.Id));
            if (twin == null)
            {
                var values = SyncedFields.Select(f => (f, line.GetStoredField(f))).Prepend(("OpportunityId", (object)opportunity.Id)).ToArray();
                twin = CorpusApiRuntime.Stored(Side("OpportunityLineItem", values));
                if (twin == null) continue;
                Put(line, "OpportunityLineItemId", twin.Id);
            }

            foreach (var f in SyncedFields) Put(twin, f, line.GetStoredField(f));
            Line(twin);
            kept.Add(twin.Id.to15());
        }

        var stale = new List<SObject>(existing.Where(e => !kept.Contains(e.Id.to15())).Select(e => e.CopyRecord()));
        if (stale.Count > 0) LocalDatabase.DeleteHandler(stale, false);
        if (lines.Length > 0 || existing.Length > 0) Refresh(new HashSet<ID> { opportunity.Id });
    }
}

public static partial class SecurityRuntime
{
    private sealed partial class Definition
    {
        public readonly HashSet<string> CustomSettings = new(StringComparer.OrdinalIgnoreCase);
    }

    internal sealed partial class Grant
    {
        public bool AllSettings;
        public readonly HashSet<string> CustomSettings = new(StringComparer.OrdinalIgnoreCase);
    }

    private static void ReadWide9Access(Definition d, global::System.Xml.Linq.XElement root)
    {
        foreach (var node in root.Elements())
            if (node.Name.LocalName == "customSettingAccesses" && Flag(node, "enabled") && Text(node, "name") is { } type) d.CustomSettings.Add(ProjectNamespace.Local(type));
    }

    private static void AddWide9Access(Grant grant, SObject set, Definition d)
    {
        AddWide11Access(grant, set, d);
        grant.AllSettings |= IsTrue(set, "PermissionsViewAllCustomSettings");
        grant.AllMetadata |= IsTrue(set, "PermissionsCustomizeApplication");
        if (d == null) return;
        grant.AllSettings |= d.UserPermissions.Contains("ViewAllCustomSettings");
        grant.CustomSettings.UnionWith(d.CustomSettings);
    }

    // Custom settings belong to administrators; others read only what they were granted.
    private static Crud? SettingAccess(Grant grant, string name)
    {
        if (!name.EndsWith("__c", StringComparison.OrdinalIgnoreCase) || string.IsNullOrEmpty(SchemaCatalog.GetCustomSettingsType(name))) return null;
        if (grant.AllMetadata) return Crud.All;
        return grant.AllSettings || grant.CustomSettings.Contains(name) ? Crud.Read : Crud.None;
    }

    // Permission rows written by Apex in a namespaced project carry the prefix.
    private static string LocalPermission(object value) => ProjectNamespace.LocalQuery(Convert.ToString(value));

    // Expired assignments grant nothing and drop out of queries.
    private static bool Expired(SObject row) =>
        row.GetStoredField("ExpirationDate") is Datetime expires && expires.getTime() <= Datetime.now().getTime();

    private static void DropExpiredAssignments(string query)
    {
        if (query.IndexOf("PermissionSetAssignment", StringComparison.OrdinalIgnoreCase) < 0 || LocalDatabase.RemoveHandler == null) return;
        foreach (var row in All("PermissionSetAssignment"))
            if (Expired(row)) LocalDatabase.RemoveHandler(row.Id);
    }

    internal static SObject RunAsUser => current;

    // Asynchronous work runs as the user who queued it.
    internal static IDisposable ResumeAs(SObject user)
    {
        var previous = current;
        if (previous?.Id == user?.Id) return null;
        var zone = UserClock.Zone;
        current = user;
        UserClock.Use(IsAutomatedProcess ? null : UserText("TimeZoneSidKey", null));
        return new Scope(() => { current = previous; UserClock.Zone = zone; });
    }
}

internal static partial class FieldConstraints
{
    private static bool HasRange(DescribeFieldResult field) =>
        field.Metadata.Precision is > 0 and <= 18 && field.getType() is DisplayType.DOUBLE or DisplayType.CURRENCY or DisplayType.PERCENT;

    // A numeric field holds at most precision minus scale digits before the point.
    private static Database.Error OutOfRange(DescribeFieldResult field, object value, SObject prior)
    {
        if (value is not (decimal or double or int or long) || !HasRange(field)) return null;
        if (value is double d && (double.IsNaN(d) || global::System.Math.Abs(d) > 1e27)) return null;
        var number = Convert.ToDecimal(value);
        var scale = global::System.Math.Clamp(field.getScale(), 0, 18);
        var limit = 1m;
        for (var i = scale; i < field.Metadata.Precision.Value; i++) limit *= 10;
        if (global::System.Math.Abs(global::System.Math.Round(number, scale, MidpointRounding.AwayFromZero)) < limit) return null;
        if (prior != null && Equals(prior.GetStoredField(field.getName()), value)) return null;
        return Error(StatusCode.NUMBER_OUTSIDE_VALID_RANGE, field.getLabel() + ": value outside of valid range on numeric field: " + number.ToString(global::System.Globalization.CultureInfo.InvariantCulture), field.getName());
    }
}
