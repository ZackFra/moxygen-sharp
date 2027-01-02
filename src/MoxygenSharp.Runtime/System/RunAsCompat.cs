using System.IO;
using System.Globalization;
using System.Reflection;
using System.Text.RegularExpressions;
using DT = global::System.DateTime;

namespace Apex.System;

// Local time of the user inside System.runAs. The default user keeps UTC arithmetic.
internal static class UserClock
{
    internal static TimeZone Zone;
    internal static bool Active => Zone != null;

    internal static void Use(string zoneId)
    {
        var zone = string.IsNullOrWhiteSpace(zoneId) ? null : TimeZone.getTimeZone(zoneId);
        Zone = zone == null || zone.getID() is "GMT" or "UTC" ? null : zone;
    }

    internal static DT ToLocal(DT utc) => Zone == null ? utc : DT.SpecifyKind(utc + Zone.OffsetAt(utc), DateTimeKind.Utc);

    internal static DT ToUtc(DT local)
    {
        if (Zone == null) return local;
        var guess = local - Zone.OffsetAt(local);
        return DT.SpecifyKind(local - Zone.OffsetAt(guess), DateTimeKind.Utc);
    }

    internal static Datetime FromLocal(Datetime wall) => Zone == null ? wall : new Datetime(ToUtc(wall.toDateTime()));
}

public sealed partial class Datetime
{
    private DT Local => UserClock.ToLocal(value);
    internal string GmtText() => value.ToString("yyyy-MM-dd HH:mm:ss");
}

public static class ScopeMine
{
    private static readonly Regex Scope = new(@"\bFROM\s+(\w+)(?:\s+(?!USING\b)\w+)?\s+(USING\s+SCOPE\s+mine)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex Where = new(@"^\s*WHERE\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex Tail = new(@"\b(WITH|GROUP\s+BY|HAVING|ORDER\s+BY|LIMIT|OFFSET|FOR\s+(UPDATE|VIEW|REFERENCE)|ALL\s+ROWS|UPDATE\s+(TRACKING|VIEWSTAT))\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    // Rewrites USING SCOPE mine as an owner filter.
    public static string Apply(string soql)
    {
        if (soql == null || soql.IndexOf("mine", StringComparison.OrdinalIgnoreCase) < 0) return soql;
        var masked = Mask(soql);
        var m = Scope.Match(masked);
        if (!m.Success) return soql;
        var fields = SchemaCatalog.GetType(m.Groups[1].Value)?.getDescribe()?.fields?.getMap();
        if (fields?.get("OwnerId") == null) return soql;

        var filter = "OwnerId = '" + UserInfo.getUserId() + "'";
        var clause = m.Groups[2];
        var head = soql.Substring(0, clause.Index) + " WHERE " + filter;
        var rest = clause.Index + clause.Length;
        var where = Where.Match(masked.Substring(rest));
        if (!where.Success) return head + " " + soql.Substring(rest);
        var from = rest + where.Length;
        var tail = Tail.Match(masked, from);
        var to = tail.Success ? tail.Index : soql.Length;
        return head + " AND (" + soql.Substring(from, to - from).Trim() + ") " + soql.Substring(to);
    }

    // Blanks literals and parenthesized groups, keeping offsets.
    private static string Mask(string s)
    {
        var chars = s.ToCharArray();
        var depth = 0;
        var quoted = false;
        for (var i = 0; i < chars.Length; i++)
        {
            var c = chars[i];
            if (quoted)
            {
                if (c == '\\' && i + 1 < chars.Length) chars[i++] = '_';
                else if (c == '\'') quoted = false;
                chars[i] = quoted ? '_' : ' ';
            }
            else if (c == '\'') { quoted = true; chars[i] = ' '; }
            else if (c == '(') { depth++; chars[i] = '_'; }
            else if (c == ')') { depth--; chars[i] = ' '; }
            else if (depth > 0) chars[i] = '_';
        }

        return new string(chars);
    }
}

public static partial class StaticDataLoader
{
    private static readonly Dictionary<string, string> Embedded = new(StringComparer.OrdinalIgnoreCase);

    public static void Register(string name, string content) => Embedded[name] = content;

    // CSV rows may use arbitrary Id values that later files refer to.
    private static readonly Dictionary<string, ID> Keys = new(StringComparer.OrdinalIgnoreCase);
    private static ID Loaded(string type, string key) => Keys.TryGetValue(type + ":" + key, out var id) && SoqlCompat.Stored(id) != null ? id : null;

    private static string[] Lines(string name)
    {
        if (name != null && Embedded.TryGetValue(name, out var content)) return content.Split('\n').Select(l => l.TrimEnd('\r')).ToArray();
        var path = name == null ? null : FindCsv(name);
        if (path == null) throw new NullPointerException("Static Resource not found: " + name);
        return File.ReadAllLines(path);
    }

    private static void Put(SObject record, SObjectType type, string header, string text)
    {
        header = header.Trim();
        var field = type.getDescribe()?.fields?.getMap()?.get(header)?.getDescribe();
        var name = field?.getName() ?? header;
        var inv = CultureInfo.InvariantCulture;
        object value = text;
        if (field != null)
        {
            if (text.Length == 0) return;
            value = field.getType() switch
            {
                DisplayType.INTEGER when int.TryParse(text, NumberStyles.Integer, inv, out var i) => i,
                DisplayType.LONG when long.TryParse(text, NumberStyles.Integer, inv, out var l) => l,
                DisplayType.DOUBLE or DisplayType.CURRENCY or DisplayType.PERCENT when decimal.TryParse(text, NumberStyles.Float, inv, out var d) => d,
                DisplayType.BOOLEAN => text.Trim().ToLowerInvariant() is "true" or "1",
                _ => text
            };
        }

        record.put(name, value);
    }
}
