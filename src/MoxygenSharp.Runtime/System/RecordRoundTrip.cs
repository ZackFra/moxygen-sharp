using global::System.Text.Json;

namespace Apex.System;

// Moxygen copies records through JSON.serialize and JSON.deserialize. These helpers
// produce the same values without writing and parsing JSON text.
public static partial class JSON
{
    [ThreadStatic] private static SObject settled;
    [ThreadStatic] private static string settledType, pendingKey, pendingName;
    [ThreadStatic] private static SObject scratch;

    public static Map<string, object> RoundTripMap(SObject record)
    {
        if (record == null || apexOrder) return (Map<string, object>)deserializeUntyped(serialize(record));
        return (Map<string, object>)RoundTripPlain(ToPlain(record, false));
    }

    public static SObject RoundTripRecord(Map<string, object> map, string typeName)
    {
        if (map == null || apexOrder) return (SObject)deserialize(serialize(map), Wide7BCompat.RecordType(typeName));
        var plain = (Map<string, object>)RoundTripPlain(ToPlain(map, false));
        var type = Wide7BCompat.RecordType(typeName);
        if (type == null || !IsRecordType(type)) return (SObject)deserialize(serialize(map), type);
        var record = (SObject)type.newInstance();
        PopulateSObject(record, plain, false);
        return record;
    }

    // Equivalent to mapFromRecord(record), put(field, value), recordFromMap(map, typeName)
    // for a record owned by the query projection. Once every stored field is known to
    // survive another round trip unchanged, later fields are appended in place.
    public static SObject RoundTripPut(SObject record, string field, object value, string typeName)
    {
        value = ApexBoxing.Unbox(value);
        var previous = settled;
        settled = null;
        if (record != null && ReferenceEquals(previous, record) && settledType == typeName && !apexOrder &&
            PlainKey(field) && record.CanAppend(field))
        {
            var plain = RoundTripPlain(ToPlain(value, false));
            if (plain is not IEnumerable || plain is string)
            {
                if (pendingKey != null)
                {
                    var last = record.FlatFields[pendingKey];
                    record.FlatFields.Remove(pendingKey);
                    record.FlatFields[pendingName] = last;
                }
                Append(record, field, plain);
                if (Settle(record, field)) settled = record;
                return record;
            }
        }

        var map = RoundTripMap(record);
        map.put(field, value);
        var result = RoundTripRecord(map, typeName);
        if (result != null && !apexOrder && result.IsFlat() && PlainKey(field) && result.FlatFields.ContainsKey(field))
        {
            pendingKey = pendingName = null;
            foreach (var key in result.FlatFields.Keys)
                if (pendingKey != null || !Settle(result, key)) return result;
            settled = result;
            settledType = typeName;
        }
        return result;
    }

    public static SObject ReleaseRoundTrip(SObject record)
    {
        settled = null;
        return record;
    }

    private static bool IsRecordType(Type type)
    {
        var clr = type.clr();
        return clr != null && typeof(SObject).IsAssignableFrom(clr) &&
            !(clr == typeof(SObject) && string.Equals(type.getName(), "SObject", StringComparison.OrdinalIgnoreCase));
    }

    private static void Append(SObject record, string key, object plain) =>
        record.put(key, plain is string quoted ? QuotedNumber(record, key, quoted) : plain);

    private static bool PlainKey(string key) =>
        !string.IsNullOrEmpty(key) && ReferenceEquals(ProjectNamespace.Local(key), key) &&
        !string.Equals(key, "attributes", StringComparison.OrdinalIgnoreCase) && IsClean(key);

    // True when another round trip would leave this field's value unchanged. A lowercase
    // key that the next round trip would rename is remembered.
    private static bool Settle(SObject record, string key)
    {
        pendingKey = pendingName = null;
        if (!PlainKey(key)) return false;
        var next = key;
        if (!key.Any(char.IsUpper) && record.ApiName != null && record.ApiName != "AggregateResult" && SchemaCatalog.Contains(record.ApiName))
            next = SchemaCatalog.GetType(record.ApiName).getDescribe().fields.getMap().get(key)?.getDescribe().getName() ?? key;
        if (!string.Equals(next, key, StringComparison.OrdinalIgnoreCase) || !PlainKey(next)) return false;
        if (!IsStable(record, next, record.FlatFields[key])) return false;
        if (next != key) { pendingKey = key; pendingName = next; }
        return true;
    }

    private static bool IsStable(SObject record, string key, object stored)
    {
        if (stored is null or int or bool) return true;
        if (stored is ID id) return ReferenceEquals(ID.Widen(id), id);
        if (stored is string text)
        {
            if (!IsClean(text)) return false;
            if (text.Length == 0 || !(char.IsDigit(text[0]) || text[0] == '-')) return true;
        }
        else if (stored is not (long or decimal or Date or Datetime)) return false;

        var probe = scratch;
        if (probe == null || probe.ApiName != record.ApiName) scratch = probe = new SObject(record.ApiName);
        probe.FlatFields.Clear();
        try { Append(probe, key, RoundTripPlain(ToPlain(stored, false))); }
        catch (Exception) { return false; }
        var again = probe.FlatFields[key];
        if (again == null || again.GetType() != stored.GetType()) return false;
        return stored switch
        {
            Datetime dt => dt.toDateTime() == ((Datetime)again).toDateTime(),
            Date d => d.toDateTime() == ((Date)again).toDateTime(),
            decimal m => decimal.GetBits(m).SequenceEqual(decimal.GetBits((decimal)again)),
            _ => stored.Equals(again)
        };
    }

    private static bool IsClean(string text)
    {
        foreach (var c in text) if (char.IsSurrogate(c)) return false;
        return true;
    }

    private static object RoundTripPlain(object plain)
    {
        switch (plain)
        {
            case null or int or bool: return plain;
            case string s when IsClean(s): return s;
            case long l: return l is >= int.MinValue and <= int.MaxValue ? (object)(int)l : plain;
            case Dictionary<string, object> dict:
                var map = new Map<string, object>();
                map.EnsureCapacity(dict.Count);
                foreach (var pair in dict)
                {
                    if (!IsClean(pair.Key)) return RoundTripText(dict);
                    map[pair.Key] = RoundTripPlain(pair.Value);
                }
                return map;
            case global::System.Collections.Generic.List<object> items:
                var list = new List<object>();
                foreach (var item in items) list.add(RoundTripPlain(item));
                return list;
            default: return RoundTripText(plain);
        }
    }

    private static object RoundTripText(object plain)
    {
        using var document = JsonDocument.Parse(JsonSerializer.SerializeToUtf8Bytes(plain, DoubleFormat.Options));
        return FromElement(document.RootElement);
    }
}

public partial class SObject
{
    internal Dictionary<string, object> FlatFields => fields;
    internal bool IsFlat() => parents.Count == 0 && children.Count == 0;
    internal bool CanAppend(string key) => IsFlat() && !fields.ContainsKey(key);
}
