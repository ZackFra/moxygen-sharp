using System.Globalization;
using System.Text.RegularExpressions;

namespace Apex.System;

// Applies defaults, auto-numbers and the constraints declared in custom
// field metadata during DML.
internal static partial class FieldConstraints
{
    private static readonly Dictionary<string, (DescribeSObjectResult Describe, DescribeFieldResult[] Fields)> Cache = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, long> Counters = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Regex FormatToken = new(@"\{(0+|YYYY|YY|MM|DD)\}", RegexOptions.Compiled);

    internal static void ResetAutoNumbers() { Counters.Clear(); Wide4ADefaults.Reset(); StandardRecordDefaults.Reset(); }

    internal static void Invalidate(string name) => Cache.Remove(name);

    internal static bool Applies(SObject record) => For(record) != null || StateCountryPicklists.Applies(record) || NameTooLong(record) || SchemaCatalog.IsListCustomSetting(record?.ApiName) || Wide16CSettings.IsSetting(record);

    // Account names hold at most 255 characters.
    private static bool NameTooLong(SObject record) => record?.ApiName == "Account" && record.GetStoredField("Name") is string { Length: > 255 };

    internal static DescribeFieldResult[] For(SObject record)
    {
        var name = record?.ApiName;
        if (name == null || (!name.EndsWith("__c", StringComparison.OrdinalIgnoreCase) && !EventBusRuntime.IsEvent(name) && !SchemaCatalog.HasStandardCustomFields(name)))
        {
            return null;
        }

        var describe = SchemaCatalog.GetType(name)?.getDescribe();
        if (describe == null)
        {
            return null;
        }

        if (!Cache.TryGetValue(name, out var cached) || !ReferenceEquals(cached.Describe, describe))
        {
            var fields = describe.fields.getMap().Values.Select(token => token.getDescribe())
                .Where(field => field.Metadata != null && !field.isCalculated() && NeedsDml(field))
                .ToArray();
            cached = (describe, fields.Length == 0 ? null : fields);
            Cache[name] = cached;
        }

        return cached.Fields;
    }

    private static bool NeedsDml(DescribeFieldResult field)
    {
        var meta = field.Metadata;
        if (meta.AutoNumber)
        {
            return true;
        }

        return !meta.IsNameField && (meta.Required || meta.Unique || meta.Restricted || meta.Length is > 0
            || meta.DefaultValue != null || field.getDefaultValue() != null || field.getType() == DisplayType.EMAIL || HasRange(field));
    }

    internal static void ApplyDefaults(List<SObject> records)
    {
        if (records == null)
        {
            return;
        }

        foreach (var record in records)
        {
            var fields = For(record);
            if (fields == null || record.Id != null)
            {
                continue;
            }

            foreach (var field in fields)
            {
                // An explicitly assigned null is kept.
                if (record.isSet(field.getName()))
                {
                    continue;
                }

                var value = FieldDefaults.Evaluate(field, record);
                if (value != null)
                {
                    record.put(field.getName(), value);
                }
            }
        }
    }

    internal static void AssignAutoNumbers(SObject record)
    {
        foreach (var field in For(record) ?? Array.Empty<DescribeFieldResult>())
        {
            if (!field.isAutoNumber())
            {
                continue;
            }

            var key = record.ApiName + "." + field.getName();
            var next = Counters.TryGetValue(key, out var counter) ? counter : field.Metadata.StartingNumber ?? 1;
            Counters[key] = next + 1;
            record.put(field.getName(), FormatAutoNumber(field.Metadata.DisplayFormat, next));
        }
    }

    internal static string FormatAutoNumber(string format, long number)
    {
        var today = Date.today();
        return FormatToken.Replace(string.IsNullOrEmpty(format) ? "{0}" : format, match => match.Groups[1].Value switch
        {
            "YYYY" => today.year().ToString("0000", CultureInfo.InvariantCulture),
            "YY" => (today.year() % 100).ToString("00", CultureInfo.InvariantCulture),
            "MM" => today.month().ToString("00", CultureInfo.InvariantCulture),
            "DD" => today.day().ToString("00", CultureInfo.InvariantCulture),
            var zeros => number.ToString(CultureInfo.InvariantCulture).PadLeft(zeros.Length, '0')
        });
    }

    internal sealed partial class Batch
    {
        private readonly Dictionary<string, Dictionary<string, string>> taken = new(StringComparer.OrdinalIgnoreCase);

        internal List<Database.Error> Check(SObject record, SObject prior)
        {
            var errors = new List<Database.Error>();
            CheckSetting(record, prior, errors);
            if (record != null && SchemaCatalog.IsListCustomSetting(record.ApiName)) CheckListSetting(record, prior, errors);
            if (NameTooLong(record))
            {
                var longName = (string)record.GetStoredField("Name");
                if (record.getOptions()?.AllowFieldTruncation == true) record.put("Name", longName.Substring(0, 255));
                else errors.add(Error(StatusCode.STRING_TOO_LONG, "Account Name: data value too large: " + longName + " (max length=255)", "Name"));
            }
            StateCountryPicklists.Check(record, prior, errors);
            var fields = For(record);
            if (fields == null)
            {
                return errors;
            }

            var missing = new List<string>();
            foreach (var field in fields)
            {
                var meta = field.Metadata;
                var name = field.getName();
                if (meta.AutoNumber || meta.IsNameField || (prior != null && !record.isSet(name)))
                {
                    continue;
                }

                var value = record.GetStoredField(name);
                if (IsBlank(value))
                {
                    if (meta.Required && field.getType() != DisplayType.BOOLEAN)
                    {
                        missing.add(name);
                    }

                    continue;
                }

                if (meta.Length is > 0 && value is string text && text.Length > meta.Length.Value)
                {
                    if (record.getOptions()?.AllowFieldTruncation == true)
                    {
                        value = text.Substring(0, meta.Length.Value);
                        record.put(name, value);
                    }
                    else
                    {
                        errors.add(Error(StatusCode.STRING_TOO_LONG, field.getLabel() + ": data value too large: " + text + " (max length=" + meta.Length.Value + ")", name));
                        continue;
                    }
                }

                if (((StaticDataLoader.Wide23DLoading ? null : InvalidEmail(field, value, prior) ?? OutOfRange(field, value, prior)) ?? OutsideDates(field, value, prior)) is { } badEmail)
                {
                    errors.add(badEmail);
                    continue;
                }

                if (meta.Restricted && value is string choice && (prior == null || !Equals(prior.GetStoredField(name), choice)))
                {
                    var allowed = new HashSet<string>(field.getPicklistValues().Select(entry => entry.getValue()), StringComparer.OrdinalIgnoreCase);
                    var choices = field.getType() == DisplayType.MULTIPICKLIST
                        ? choice.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                        : new[] { choice };
                    var invalid = allowed.Count == 0 ? null : choices.FirstOrDefault(item => !allowed.Contains(item));
                    if (invalid != null)
                    {
                        errors.add(Error(StatusCode.INVALID_OR_NULL_FOR_RESTRICTED_PICKLIST, field.getLabel() + ": bad value for restricted picklist field: " + invalid, name));
                        continue;
                    }
                    if (UnavailableChoice(record, prior, field, choices) is { } unavailable)
                    {
                        errors.add(unavailable);
                        continue;
                    }
                }

                if (meta.Unique)
                {
                    var owner = Owner(record.Id);
                    if (Taken(record.ApiName, field).TryGetValue(Key(value), out var existing) && (owner == null || existing != owner))
                    {
                        errors.add(Error(StatusCode.DUPLICATE_VALUE, "duplicate value found: " + name + " duplicates value on record with id: " + existing, name));
                    }
                }
            }

            if (missing.Count > 0)
            {
                var error = Error(StatusCode.REQUIRED_FIELD_MISSING, "Required fields are missing: [" + string.Join(", ", missing) + "]", null);
                foreach (var name in missing)
                {
                    error.AddField(name);
                }

                errors.Insert(0, error);
            }

            return errors;
        }

        // Records the unique values of an accepted row for later rows in the batch.
        internal void Accept(SObject record, SObject prior)
        {
            AcceptSetting(record, prior);
            if (prior == null && record != null && SchemaCatalog.IsListCustomSetting(record.ApiName) && record.GetStoredField("Name") is string listName)
                ListNames(record.ApiName)[listName] = listName;

            foreach (var field in For(record) ?? Array.Empty<DescribeFieldResult>())
            {
                var name = field.getName();
                if (!field.Metadata.Unique || !record.isSet(name))
                {
                    continue;
                }

                var values = Taken(record.ApiName, field);
                var owner = Owner(record.Id) ?? "<unknown>";
                var old = prior?.GetStoredField(name);
                if (!IsBlank(old) && values.TryGetValue(Key(old), out var holder) && holder == owner)
                {
                    values.Remove(Key(old));
                }

                var value = record.GetStoredField(name);
                if (!IsBlank(value))
                {
                    values[Key(value)] = owner;
                }
            }
        }

        // Salesforce rejects duplicate list custom setting names within one DML statement.
        private void CheckListSetting(SObject record, SObject prior, List<Database.Error> errors)
        {
            if (prior != null || record.GetStoredField("Name") is not string name || IsBlank(name)) return;
            if (ListNames(record.ApiName).ContainsKey(name))
                errors.add(Error("FIELD_INTEGRITY_EXCEPTION", "There is already an item in this list with the name " + name, "Name"));
        }

        private Dictionary<string, string> ListNames(string objectName)
        {
            var cacheKey = objectName + ".Name";
            if (!taken.TryGetValue(cacheKey, out var values)) taken[cacheKey] = values = new Dictionary<string, string>(StringComparer.Ordinal);
            return values;
        }

        private Dictionary<string, string> Taken(string objectName, DescribeFieldResult field)
        {
            var cacheKey = objectName + "." + field.getName();
            if (taken.TryGetValue(cacheKey, out var values))
            {
                return values;
            }

            values = new Dictionary<string, string>(field.Metadata.CaseSensitive ? StringComparer.Ordinal : StringComparer.OrdinalIgnoreCase);
            var rows = LocalDatabase.QueryHandler?.Invoke("SELECT Id, " + field.getName() + " FROM " + objectName, new Map<string, object>());
            foreach (var row in rows ?? new List<SObject>())
            {
                var value = row.GetStoredField(field.getName());
                if (!IsBlank(value))
                {
                    values[Key(value)] = Owner(row.Id);
                }
            }

            taken[cacheKey] = values;
            return values;
        }
    }

    private static string Owner(ID id)
    {
        var text = id?.ToString();
        return text == null ? null : text.Length > 15 ? text.Substring(0, 15) : text;
    }

    private static string Key(object value) => value switch
    {
        string text => text,
        int or long or double or float or decimal => Convert.ToDecimal(value, CultureInfo.InvariantCulture).ToString("G29", CultureInfo.InvariantCulture),
        _ => Convert.ToString(value, CultureInfo.InvariantCulture)
    };

    private static bool IsBlank(object value) => value == null || (value is string text && string.IsNullOrWhiteSpace(text));

    private static Database.Error Error(string code, string message, string field)
    {
        var error = new Database.Error { message = message, statusCode = code };
        if (field != null)
        {
            error.AddField(field);
        }

        return error;
    }
}
