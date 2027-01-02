using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using ClrType = System.Type;

namespace Apex.System;

public sealed partial class ID
{
    internal string JsonText;
    internal bool Malformed;

    internal static ID ForRecord(string text)
    {
        if (text.Length is 15 or 18 && text.Trim().Length == text.Length)
        {
            var id = new ID(text);
            if (text.Length == 15) id.JsonText = text;
            return id;
        }
        return new ID(text, true) { JsonText = text, Malformed = true };
    }
}

public partial class Address
{
    internal static string NameOn(string type, string field)
    {
        var prefixes = type switch
        {
            "Account" or "Order" or "Contract" or "Quote" => new[] { "Billing", "Shipping" },
            "Contact" => new[] { "Mailing", "Other" },
            "Lead" or "User" or "Organization" => new[] { "" },
            _ => Array.Empty<string>()
        };
        foreach (var p in prefixes) if (string.Equals(p + "Address", field, StringComparison.OrdinalIgnoreCase)) return p + "Address";
        return null;
    }
}

public partial class SObject
{
    private Dictionary<string, (object Held, object Shown)> jsonShown;

    internal void NoteJsonShown(string key, object shown) =>
        (jsonShown ??= new(StringComparer.OrdinalIgnoreCase))[key] = (fields.GetValueOrDefault(key), shown);

    internal object JsonShown(string key, object value)
    {
        if (value is ID { JsonText: { } text }) return text;
        if (jsonShown != null && value != null && jsonShown.TryGetValue(key, out var s) && (ReferenceEquals(s.Held, value) || value is decimal && Equals(s.Held, value))) return s.Shown;
        return value;
    }

    internal string JsonUrlId()
    {
        if (fields.TryGetValue("Id", out var v) && v is ID { JsonText: { } text })
            return global::System.Net.WebUtility.UrlEncode(text);
        return Id?.ToString();
    }

    internal bool HasJsonIds => jsonIds;
    private bool jsonIds;
    internal void NoteJsonId() => jsonIds = true;

    internal Database.Error MalformedJsonId()
    {
        foreach (var (k, v) in fields)
        {
            if (v is not ID { Malformed: true } id || id.JsonText.Length == 0) continue;
            var field = SoqlCompat.Field(ApiName, k);
            var name = field?.getName() ?? k;
            var label = string.Equals(name, "Id", StringComparison.OrdinalIgnoreCase) ? ApiName + " ID" : field?.getLabel() ?? name;
            var e = new Database.Error { statusCode = StatusCode.MALFORMED_ID, message = label + ": id value of incorrect type: " + id.JsonText };
            e.AddField(name);
            return e;
        }
        return null;
    }

    private void CopyJsonShown(SObject copy) { copy.jsonShown = jsonShown == null ? null : new(jsonShown, jsonShown.Comparer); copy.jsonIds = jsonIds; }
}

public static partial class JSON
{
    private const string Tail = " or request may be missing a required field";
    private const string NoPlace = " at [Source: N/A; line: -1, column: -1][line:-1, column:-1]";
    private static readonly ConditionalWeakTable<object, Tuple<int, bool>> Pages = new();
    private static readonly HashSet<string> AddressParts = new() { "city", "country", "countryCode", "geocodeAccuracy", "latitude", "longitude", "postalCode", "state", "stateCode", "street" };

    private static string Unescaped(string json) =>
        json == null || !json.Contains("\\u") ? json : Regex.Replace(json, @"\\\\|\\u(00[789][0-9A-Fa-f]|202[89])", m => m.Groups[1].Success ? ((char)Convert.ToInt32(m.Groups[1].Value, 16)).ToString() : m.Value);

    private static string RawOf(Map<string, object> map, string key, object value)
    {
        if (value is string s) return s;
        if (value is bool b) return b ? "true" : "false";
        if (value == null) return "null";
        var n = reading == null ? null : NodeOf(map);
        return n?.Members != null && n.Members.TryGetValue(key, out var c) ? reading.Text.Substring(c.Start, c.End - c.Start) : Convert.ToString(value, CultureInfo.InvariantCulture);
    }

    private static string TokenOf(Map<string, object> map, string key, object value) => value switch
    {
        null => "VALUE_NULL value null",
        string s => "VALUE_STRING value " + s,
        true => "VALUE_TRUE value true",
        false => "VALUE_FALSE value false",
        Map<string, object> => "START_OBJECT value {",
        IList => "START_ARRAY value [",
        _ => (RawOf(map, key, value) is var r && r.IndexOfAny(new[] { '.', 'e', 'E' }) < 0 ? "VALUE_NUMBER_INT value " : "VALUE_NUMBER_FLOAT value ") + r
    };

    private static JSONException Refused(string kind, Map<string, object> map, string key, string place) =>
        new("Cannot deserialize instance of " + kind + " from " + TokenOf(map, key, map.get(key)) + Tail + place);

    private static void PopulateTop(SObject sobj, Map<string, object> map, bool strict, ClrType target)
    {
        if (!userRead || target != typeof(SObject)) { PopulateSObject(sobj, map, strict); return; }
        try { PopulateSObject(sobj, map, strict); }
        catch (JSONException e) when (e.Message.StartsWith("Cannot deserialize instance of ", StringComparison.Ordinal) && e.Message.EndsWith(']'))
        {
            var m = Regex.Replace(e.Message, @"START_ARRAY value \[line:\d+, column:\d+\]$", "START_ARRAY value [" + Tail);
            m = Regex.Replace(m, @" at \[line:\d+, column:\d+\]$", "");
            throw new JSONException(m + NoPlace, e);
        }
    }

    // Handles the members of a record that need the org reader's own rules. True when the member is done.
    private static bool ReadMember(SObject sobj, Map<string, object> map, string given, string key, bool strict)
    {
        var value = map.get(given);
        var owner = sobj.ApiName;
        if (owner == null || owner is "SObject" or "AggregateResult" || !SchemaCatalog.Contains(owner)) return false;
        var field = SoqlCompat.Field(owner, key);
        if (key.EndsWith("Address", StringComparison.OrdinalIgnoreCase) && value != null && Address.NameOn(owner, key) is { } place)
        {
            if (value is not Map<string, object> parts) throw Refused(place, map, given, "");
            foreach (var part in parts.keySet())
            {
                if (!AddressParts.Contains(part)) throw Refused(place, parts, part, RecordPlace(parts, part, true));
                if (part is "latitude" or "longitude" && parts.get(part) is string t && !double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out _))
                    throw Refused(place, parts, part, RecordPlace(parts, parts.keySet().First()));
            }
            sobj.put(key, parts);
            sobj.NoteJsonShown(key, Address.FromJson(parts));
            return true;
        }

        if (field == null)
        {
            if (value is not Map<string, object> inner) return false;
            if (SoqlCompat.Child(owner, key) is { } link && link.getChildSObject()?.ToString() is { } childType && SchemaCatalog.Contains(childType))
            {
                sobj.putSObjects(key, ReadChildren(map, given, inner, childType, strict));
                return true;
            }
            if (inner.containsKey("records")) return false;
            var parentType = Wide6ACompat.ParentType(sobj, key);
            if (parentType == null || parentType == "SObject" || !SchemaCatalog.Contains(parentType)) return false;
            var parent = SchemaCatalog.NewSObject(parentType);
            try { PopulateSObject(parent, inner, strict); }
            catch (JSONException e) when (e.Message.StartsWith("Cannot deserialize instance of ", StringComparison.Ordinal))
            {
                throw new JSONException(Regex.Replace(e.Message, "^Cannot deserialize instance of [a-z0-9]+ ", "Cannot deserialize instance of <unknown> "), e);
            }
            sobj.putSObject(key, parent);
            return true;
        }

        if (value == null) return false;
        var type = field.getType();
        if (type is DisplayType.ID or DisplayType.REFERENCE && !owner.EndsWith("__mdt", StringComparison.OrdinalIgnoreCase) && !owner.EndsWith("__e", StringComparison.OrdinalIgnoreCase))
        {
            var kind = type == DisplayType.ID || SoqlCompat.Same(key, "Id") ? "id" : "reference";
            if (value is Map<string, object>) throw Refused(kind, map, given, RecordPlace(map, given));
            if (value is IList) throw new JSONException("Cannot deserialize instance of " + kind + " from START_ARRAY value " + RecordPlace(map, given)[4..]);
            if (value is not (string or bool or int or long or decimal or double)) return false;
            var id = ID.ForRecord(RawOf(map, given, value));
            if (id.JsonText == null) return false;
            sobj.PutInternal(key, id);
            if (id.Malformed) sobj.NoteJsonId();
            return true;
        }
        if (type == DisplayType.BASE64 && (field.HasDeclaredType || OrgACompat.Find(owner, key) is { Type: "base64" }))
            throw Refused("base64", map, given, RecordPlace(map, given));
        return false;
    }

    private static List<SObject> ReadChildren(Map<string, object> outer, string given, Map<string, object> page, string childType, bool strict)
    {
        var rows = new List<SObject>();
        var total = 0;
        var done = false;
        foreach (var k in page.keySet())
        {
            var v = page.get(k);
            switch (k)
            {
                case "totalSize":
                    if (v is int or long or decimal or double) total = (int)Convert.ToDouble(v, CultureInfo.InvariantCulture);
                    else if (v is string s && !int.TryParse(s, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out total))
                        throw new JSONException("For input string: \"" + s + "\"" + RecordPlace(page, k));
                    break;
                case "done":
                    done = v is true || v is string d && d.Trim() == "true";
                    break;
                case "records":
                    if (v == null) break;
                    if (v is not IList items) throw new JSONException("Records must start with '['");
                    foreach (var item in items)
                    {
                        if (item is not Map<string, object> row) continue;
                        var child = SchemaCatalog.NewSObject(childType);
                        PopulateSObject(child, row, strict);
                        rows.add(child);
                    }
                    break;
                case "nextRecordsUrl" or "entityTypeName" or "queryLocator":
                    break;
                default:
                    throw new JSONException("Invalid field in QueryResult: '" + k + "'");
            }
        }
        Pages.AddOrUpdate(rows, Tuple.Create(total, done));
        return rows;
    }

    private static object PageSize(List<SObject> rows) => rows != null && Pages.TryGetValue(rows, out var p) ? p.Item1 : rows?.size() ?? 0;
    private static bool PageDone(List<SObject> rows) => rows == null || !Pages.TryGetValue(rows, out var p) || p.Item2;

    private static void NoteReal(SObject sobj, string key, object stored)
    {
        if (stored is not decimal d || d == 0) return;
        var f = (double)d;
        var abs = global::System.Math.Abs(f);
        if (abs >= 1e7 || abs < 1e-3) sobj.NoteJsonShown(key, f);
    }

    private static object ShownOut(SObject sobj, string key, object value, HashSet<object> visiting, bool suppress)
    {
        if (apexOrder)
        {
            var held = value;
            value = sobj.JsonShown(key, value);
            if (value is double d && held is not double) return Wide15ANumber.Raw(DoubleFormat.Format(d));
            if (value is Blob b)
            {
                var bytes = b.bytes();
                return new Dictionary<string, object> { ["asByteArray"] = Convert.ToBase64String(bytes), ["inputStream"] = new Dictionary<string, object>(), ["length"] = bytes.Length, ["maxToKeep"] = bytes.Length + 1 };
            }
        }
        return RecordFieldOut(value, visiting, suppress);
    }

    private static void CheckClock(string text, Match m)
    {
        var (names, max) = (new[] { "hourOfDay", "minuteOfHour", "secondOfMinute" }, new[] { 23, 59, 59 });
        for (var g = 1; g <= 3; g++)
            if (Part(m, g, 0) is var v && v > max[g - 1])
                throw new JSONException($"Cannot parse \"{text}\": Value {v} for {names[g - 1]} must be in the range" + Where((reading.At?.Start ?? 0) + 1));
    }
}
