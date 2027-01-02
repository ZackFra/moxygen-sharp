namespace Apex.System;

internal static class Wide23BDml
{
    [ThreadStatic] private static HashSet<string> cutEmails;

    // Standard auto-numbers are never read from the record an upsert is given.
    internal static object UpsertValue(DescribeFieldResult key, object value) =>
        value != null && key.Metadata == null && !key.isCustom() && key.isAutoNumber() ? null : value;

    internal static bool CutEmail(string owner, string field, string text, int max)
    {
        if (SoqlCompat.Field(owner, field) is not { } f || f.getType() != DisplayType.EMAIL || f.isCalculated()) return false;
        if (!FieldConstraints.W23BIsEmail(text)) return false;
        (cutEmails ??= new()).Add(text.Substring(0, max));
        return true;
    }

    internal static bool WasCut(string text) => cutEmails != null && text != null && cutEmails.Contains(text);
    internal static void Done() => cutEmails = null;

    internal static ID RecordTypeFor(DescribeSObjectResult describe, ID id, bool loadDefaults)
    {
        if (id == null || CorpusApiRuntime.IsDeletedHandler == null || SecurityRuntime.InEngine) return id;
        var owner = describe.getName();
        if (owner == null || owner.Contains("__") || OrgACompat.Object(owner) == null) return id;
        var known = describe.getRecordTypeInfos().FirstOrDefault(i => i.getRecordTypeId() == id);
        if (known != null && !known.isMaster()) return id;
        if (known == null && id.to15().StartsWith("012") && id.to15() != "012000000000000" && SoqlCompat.Stored(id) != null) return id;
        if (loadDefaults) throw new SObjectException("Record Type is Unavailable");
        return null;
    }
}

internal static partial class FieldConstraints
{
    internal static bool W23BIsEmail(string text) => EmailShape.IsMatch(text.Trim());
}
