using System.Globalization;
using System.Text.RegularExpressions;

namespace Apex.System;

// Test.loadData parsing rules observed on a Salesforce org.
public static partial class StaticDataLoader
{
    private static readonly Regex XsdDate = new(@"^\d{4}-\d{2}-\d{2}(Z|[+-]\d{2}:\d{2})?$", RegexOptions.Compiled);
    private static readonly Regex XsdMoment = new(@"^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}(\.\d+)?(Z|[+-]\d{2}:?\d{2})?$", RegexOptions.Compiled);

    private static void CheckHeaders(string owner, List<string> headers)
    {
        // The local catalog of standard fields is incomplete, so only custom objects reject unknown columns.
        foreach (var h in headers.Select(h => h.Trim()))
            if (h.Contains('.') && !h.Contains(':')) throw new StringException("Unknown field: " + h);
        if (!owner.EndsWith("__c", StringComparison.OrdinalIgnoreCase)) return;
        foreach (var h in headers.Select(h => h.Trim()))
            if (h.Length > 0 && !h.Contains('.') && !h.Contains(':') && SoqlCompat.Field(owner, h) == null) throw new StringException("Unknown field: " + h);
    }

    private static object Checked(DescribeFieldResult field, string text, object value)
    {
        var inv = CultureInfo.InvariantCulture;
        switch (field.getType())
        {
            case DisplayType.DOUBLE or DisplayType.CURRENCY or DisplayType.PERCENT when value is string:
                throw new StringException($"CSV Parse error: '{text}' is not valid for the type xsd:double");
            case DisplayType.INTEGER when value is string:
                throw new StringException($"CSV Parse error: '{text}' is not valid for the type xsd:int");
            case DisplayType.BOOLEAN when text.ToLowerInvariant() is not ("0" or "1" or "true" or "false"):
                throw new StringException($"CSV Parse error: '{text}' is not valid for type xsd:boolean, should be '0', '1', 'true' or 'false'");
            case DisplayType.DATE:
                if (!XsdDate.IsMatch(text) || !global::System.DateTime.TryParseExact(text[..10], "yyyy-MM-dd", inv, DateTimeStyles.None, out var day))
                    throw new StringException($"CSV Parse error: '{text}' is not a valid value for the type xsd:date");
                return new Date(day);
            case DisplayType.DATETIME:
                var iso = Regex.Replace(text, @"([+-]\d{2})(\d{2})$", "$1:$2");
                if (!XsdMoment.IsMatch(text) || !global::System.DateTime.TryParse(iso, inv, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var at))
                    throw new StringException($"CSV Parse error: '{text}' is not a valid value for the type xsd:dateTime");
                return new Datetime(at);
        }
        return value;
    }

    private static void Insert(List<SObject> rows)
    {
        Wide23DLoading = true;
        try { StandardRecordDefaults.Lenient(() => Database.insert(rows)); }
        catch (DmlException e) when (e.Rows().Count > 0) { throw LoadFailure(e); }
        finally { Wide23DLoading = false; }
    }

    // Loaded rows carry the audit fields and owner assigned on insert.
    private static void FillStored(List<SObject> rows)
    {
        foreach (var row in rows)
        {
            if (SoqlCompat.Stored(row.Id) is not { } stored) continue;
            foreach (var name in SecurityRuntime.AuditFields.Append("OwnerId"))
                if (!row.isSet(name) && stored.GetStoredField(name) is { } v) row.FlatFields[name] = v;
            FillComputed(row, stored);
            if (Wide16CSettings.IsSetting(row))
                foreach (var name in new[] { "SetupOwnerId", "Name" })
                    if (stored.GetStoredField(name) is { } v) row.FlatFields[name] = v;
            row.Wide23DScaleAccessorNumbers();
        }
    }
}
