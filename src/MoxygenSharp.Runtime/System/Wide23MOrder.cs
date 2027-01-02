namespace Apex.System;

// When a row breaks several rules, Salesforce reports an Id of the wrong type first, then malformed
// values, then lookups to missing or deleted rows, and missing required fields last.
internal static partial class StandardRecordDefaults
{
    internal static Database.Error Ranked(SObject r, bool inserting, Database.Error first)
    {
        if (first == null || first.statusCode == StatusCode.MALFORMED_ID || r?.ApiName is not ("Account" or "Contact" or "Opportunity" or "Case" or "Task" or "Event" or "Lead")) return first;
        if (lenient > 0 || CorpusApiRuntime.IsDeletedHandler == null) return first;
        SObject prior = null;
        if (inserting) { if (r.Id != null) return first; }
        else if (r.Id == null || (prior = CorpusApiRuntime.Stored(r.Id)) == null) return first;

        var lookups = Lookups.GetValueOrDefault(r.ApiName);
        if (lookups != null && CheckLookups(r, prior, lookups, true) is { } wrong) return wrong;
        var code = first.statusCode;
        var missing = code == StatusCode.REQUIRED_FIELD_MISSING;
        var dangling = code is StatusCode.INSUFFICIENT_ACCESS_ON_CROSS_REFERENCE_ENTITY or StatusCode.ENTITY_IS_DELETED or StatusCode.INVALID_CROSS_REFERENCE_KEY;
        if (!missing && !dangling) return first;
        if ((FieldConstraints.InvalidStandardEmail(r, inserting) ?? FieldConstraints.Overlong(r, inserting)?[0]) is { } malformed) return malformed;
        return missing && lookups != null && r.ApiName != "Event" ? CheckLookups(r, prior, lookups, false) ?? first : first;
    }
}
