using System.Globalization;
using System.Text.RegularExpressions;
using ClrType = System.Type;

namespace Apex.System;

public static partial class JSON
{
    // A null element is refused where a collection holds Apex objects or other collections.
    private static void CheckNullElement(object container, int index, string key, ClrType target)
    {
        if (reading == null || reading.Inside == 0 || target == null) return;
        string name;
        if (UserClass(target)) name = ApexTypeName(target);
        else if (target.IsGenericType && target.GetGenericTypeDefinition() is var g && (g == typeof(List<>) || g == typeof(Set<>) || g == typeof(Map<,>))) name = ApexCovariance.Name(target);
        else return;
        var n = NodeOf(container);
        var at = n?.Start ?? 0;
        if (key == null) { if (n?.Items != null && index > 0 && index <= n.Items.Count) at = n.Items[index - 1].End - 1; }
        else if (n?.Members != null && n.Members.TryGetValue(key, out var c) && n.Order.IndexOf(c) is var k and > 0) at = n.Order[k - 1].End - 1;
        throw new JSONException("Expected " + name + " but found null at" + Where(at + 1));
    }

    private static void CheckKeys(object map)
    {
        if (apexOrder && map is INullKeyMap { HasNullKey: true }) throw new JSONException("Unable to serialize a map with a null key.");
    }

    // Base64 errors reach user code as a StringException.
    private static StringException BadBase64(char c)
    {
        var e = new StringException("Unrecognized base64 character: " + c);
        e.Data["w22c"] = true;
        return e;
    }

    // ---------- SObject fields ----------

    private static readonly Regex RecordDay = new(@"^\+?([0-9]{1,9})(?:-([0-9]{1,2})(?:-([0-9]{1,2}))?)?\z", RegexOptions.Compiled);
    private static readonly Regex RecordMoment = new(@"^\+?([0-9]{1,9})(?:-([0-9]{1,2})(?:-([0-9]{1,2}))?)?(?:[Tt](?:([0-9]{1,2})(?::([0-9]{1,2})(?::([0-9]{1,2})(?:[.,]([0-9]+))?)?)?)?([Zz]|[+-][0-9]{2}(?::?[0-9]{2})?)?)?\z", RegexOptions.Compiled);

    private static object RecordFieldOut(object value, HashSet<object> visiting, bool suppress) =>
        apexOrder && value is Datetime dt ? dt.toDateTime().ToString("yyyy-MM-dd'T'HH:mm:ss.fff'+0000'", CultureInfo.InvariantCulture) : ToPlain(value, visiting, suppress);

    private static void CheckRecord(object value, ClrType target, string token)
    {
        if (reading == null || value == null || target == null || value is Map<string, object> or SObject || !typeof(SObject).IsAssignableFrom(target)) return;
        throw NotRecord(token);
    }

    private static JSONException NotRecord(string token) =>
        new("Json Deserialization failed on token '" + (token ?? "null") + "' and has left off in the middle of parsing a row. Will go to end of row to begin parsing the next row");

    private static string RecordPlace(Map<string, object> map, string key, bool end = false)
    {
        var n = reading == null ? null : NodeOf(map);
        if (n?.Members == null || !n.Members.TryGetValue(key, out var c)) return " at [line:1, column:2]";
        if (end) return " at" + Where(c.End);
        var k = n.Order.IndexOf(c);
        return " at" + Where(k > 0 ? n.Order[k - 1].End : n.Start + 1);
    }

    private static void CheckAttributes(Map<string, object> map, string key)
    {
        if (!userRead) return;
        var v = map.get(key);
        if (v == null || v is Map<string, object>) return;
        if (v is string) throw new JSONException("Value does not match expected type.");
        throw new JSONException("Can not deserialize: unexpected array" + RecordPlace(map, key));
    }

    private static string RecordKind(SObject sobj, string key, out bool sure)
    {
        sure = false;
        var owner = sobj.ApiName;
        if (owner == null || key == null || owner == "SObject") return null;
        var field = SoqlCompat.Field(owner, key);
        if (field == null) return null;
        var kind = field.getType() switch
        {
            DisplayType.STRING => "string", DisplayType.TEXTAREA => "textarea", DisplayType.EMAIL => "email", DisplayType.PHONE => "phone",
            DisplayType.URL => "url", DisplayType.PICKLIST => "picklist", DisplayType.MULTIPICKLIST => "multipicklist", DisplayType.COMBOBOX => "combobox",
            DisplayType.ENCRYPTEDSTRING => "encryptedstring", DisplayType.INTEGER => "int", DisplayType.LONG => "long", DisplayType.DOUBLE => "double",
            DisplayType.CURRENCY => "currency", DisplayType.PERCENT => "percent", DisplayType.BOOLEAN => "boolean", DisplayType.DATE => "date",
            DisplayType.DATETIME => "datetime", DisplayType.TIME => "time", _ => null
        };
        if (kind == null) return null;
        if (field.HasDeclaredType) sure = field.Metadata.Type != null;
        else if (OrgACompat.Find(owner, key) is { } known) sure = known.Type == kind;
        else if (key.Contains("__")) return null;
        else if (StandardCatalog.Get(owner)?.Find(key) == null && !string.Equals(key, "CreatedDate", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(key, "LastModifiedDate", StringComparison.OrdinalIgnoreCase) && !string.Equals(key, "SystemModstamp", StringComparison.OrdinalIgnoreCase)) return null;
        return kind;
    }

    // Converts one SObject field the way the org's JSON reader does.
    private static object RecordField(SObject sobj, Map<string, object> map, string given, string key, object value)
    {
        if (!userRead || value == null || sobj.ApiName == null) return UserField(sobj, key, value);
        var kind = RecordKind(sobj, key, out var sure);
        if (kind == null)
        {
            if (value is not Map<string, object> && sobj.ApiName != "SObject" && SoqlCompat.Field(sobj.ApiName, key) == null && SchemaCatalog.Contains(sobj.ApiName))
            {
                if (SoqlCompat.Relationship(sobj.ApiName, key) != null) throw new JSONException("The value provided for foreign key reference " + key + " is not a nested SObject");
                if (SoqlCompat.Child(sobj.ApiName, key) != null) throw new JSONException("QueryResult must start with '{'");
            }
            return UserField(sobj, key, value);
        }
        var inv = CultureInfo.InvariantCulture;
        string Raw()
        {
            if (value is string s) return s;
            if (value is bool b) return b ? "true" : "false";
            var n = reading == null ? null : NodeOf(map);
            return n?.Members != null && n.Members.TryGetValue(given, out var c) ? reading.Text.Substring(c.Start, c.End - c.Start) : Convert.ToString(value, inv);
        }
        bool Whole() => value is int or long || value is decimal && Raw().IndexOfAny(new[] { '.', 'e', 'E' }) < 0;
        object Bad(bool end = false)
        {
            if (!sure) return UserField(sobj, key, value);
            const string tail = " or request may be missing a required field";
            var head = "Cannot deserialize instance of " + kind + " from ";
            if (value is Map<string, object> inner)
            {
                if (kind != "date") throw new JSONException(head + "START_OBJECT value {" + tail + RecordPlace(map, given));
                var n = reading == null ? null : NodeOf(inner);
                var place = " at" + Where((n?.Start ?? 0) + 1);
                throw new JSONException(head + (inner.size() == 0 ? "END_OBJECT value }" : "FIELD_NAME value " + inner.keySet().First()) + tail + place);
            }
            if (value is global::System.Collections.IList) throw new JSONException(head + "START_ARRAY value " + RecordPlace(map, given)[4..]);
            var token = value switch
            {
                string => "VALUE_STRING", true => "VALUE_TRUE", false => "VALUE_FALSE", _ => Whole() ? "VALUE_NUMBER_INT" : "VALUE_NUMBER_FLOAT"
            };
            throw new JSONException(head + token + " value " + Raw() + tail + (kind is "date" or "time" ? "" : RecordPlace(map, given, end)));
        }

        var nested = value is Map<string, object> or global::System.Collections.IList;
        var number = value is int or long or decimal or double;
        switch (kind)
        {
            case "int" or "long":
                if (nested) return Bad();
                if (number)
                {
                    if (value is double dd && !(global::System.Math.Abs(dd) < 7e28)) return Bad(true);
                    var w = decimal.Truncate(Convert.ToDecimal(value, inv));
                    if (kind == "int") return w is >= int.MinValue and <= int.MaxValue ? (int)w : Bad(true);
                    return w is >= long.MinValue and <= long.MaxValue ? (long)w : Bad(true);
                }
                return Placed(sobj, map, given, key, value);
            case "double" or "currency" or "percent":
                if (nested) return Bad();
                var real = Placed(sobj, map, given, key, value);
                if (real is not (int or long or decimal or double)) return real;
                var f = Convert.ToDouble(real, inv);
                return global::System.Math.Abs(f) < 7e28 ? DoubleDecimal.From(f) : real;
            case "boolean":
                switch (value)
                {
                    case bool: return value;
                    case string s:
                        return s.Trim() switch { "true" => true, "false" or "" => false, _ => Bad() };
                }
                return number && Whole() ? Convert.ToDecimal(value, inv) != 0 : Bad();
            case "date":
                if (number && Whole())
                {
                    var ms = Convert.ToDecimal(value, inv);
                    if (ms is >= 1 and <= 9999) return Date.newInstance((int)ms, 1, 1);
                    return ms is >= 1000000000 and <= 253402300799999m ? Datetime.newInstance((long)ms).dateGmt() : value;
                }
                if (value is string day)
                {
                    var m = RecordDay.Match(day);
                    if (!m.Success) return Bad();
                    int y = Part(m, 1, 0), mo = Part(m, 2, 1), d = Part(m, 3, 1);
                    if (y is < 1 or > 9999) return value;
                    if (mo is < 1 or > 12 || d < 1 || d > DateTime.DaysInMonth(y, mo)) return Bad();
                    return Date.newInstance(y, mo, d);
                }
                return Bad();
            case "datetime":
                if (number && Whole())
                {
                    var ms = Convert.ToDecimal(value, inv);
                    if (ms is >= 1 and <= 9999) return Datetime.newInstanceGmt((int)ms, 1, 1, 0, 0, 0);
                    return ms is >= 1000000000 and <= 253402300799999m ? Datetime.newInstance((long)ms) : value;
                }
                if (value is string moment)
                {
                    var t = moment.Trim();
                    if (t.Length == 0) return null;
                    if (t[0] == '-' && t.Length > 1 && char.IsAsciiDigit(t[1])) return value;
                    if (t.Length > 9 && t.All(char.IsAsciiDigit)) return long.TryParse(t, NumberStyles.None, inv, out var big) && big <= 253402300799999L ? Datetime.newInstance(big) : value;
                    var m = RecordMoment.Match(t);
                    if (!m.Success) return Bad();
                    var y = Part(m, 1, 0);
                    if (y > 9999) return value;
                    if (y < 1) return value;
                    try
                    {
                        var frac = m.Groups[7].Value;
                        var at = new DateTime(y, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddMonths(Part(m, 2, 1) - 1).AddDays(Part(m, 3, 1) - 1)
                            .AddHours(Part(m, 4, 0)).AddMinutes(Part(m, 5, 0)).AddSeconds(Part(m, 6, 0))
                            .AddMilliseconds(frac.Length == 0 ? 0 : int.Parse(frac.PadRight(3, '0')[..3], inv));
                        var zone = m.Groups[8].Value;
                        if (zone.Length > 1)
                        {
                            var z = zone[1..].Replace(":", "");
                            var off = int.Parse(z[..2], inv) * 60 + (z.Length > 2 ? int.Parse(z[2..], inv) : 0);
                            at = at.AddMinutes(zone[0] == '-' ? off : -off);
                        }
                        return new Datetime(at);
                    }
                    catch (ArgumentOutOfRangeException) { return value; }
                }
                return Bad();
            case "time":
                if (number && Whole()) return value;
                if (value is string clock && IsoTime.Match(clock) is { Success: true } cm) return Part(cm, 1, 0) > 23 || Part(cm, 2, 0) > 59 || Part(cm, 3, 0) > 59 ? Bad() : ReadTime(clock);
                return Bad();
            default:
                if (value is string) return value;
                if (nested) return Bad();
                return number || value is bool ? Raw() : value;
        }
    }

    private static int Part(Match m, int g, int fallback) => m.Groups[g].Success ? int.Parse(m.Groups[g].Value, CultureInfo.InvariantCulture) : fallback;

    private static object Placed(SObject sobj, Map<string, object> map, string given, string key, object value)
    {
        try { return UserField(sobj, key, value); }
        catch (JSONException e) when (e.Message.EndsWith(" at [line:1, column:2]", StringComparison.Ordinal))
        {
            throw new JSONException(e.Message[..^" at [line:1, column:2]".Length] + RecordPlace(map, given), e);
        }
    }

    // A parent given without attributes reports conversion errors with an unknown type.
    private static void PopulateBare(SObject parent, Map<string, object> map, bool strict)
    {
        try { PopulateSObject(parent, map, strict); }
        catch (JSONException e) when (userRead && e.Message.StartsWith("Cannot deserialize instance of ", StringComparison.Ordinal))
        {
            throw new JSONException(Regex.Replace(e.Message, "^Cannot deserialize instance of [a-z]+ ", "Cannot deserialize instance of <unknown> "), e);
        }
    }
}
