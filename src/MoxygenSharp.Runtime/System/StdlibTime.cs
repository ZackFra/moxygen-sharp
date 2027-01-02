using global::System.Collections.Concurrent;
using global::System.Globalization;
using global::System.Text.RegularExpressions;
using DT = global::System.DateTime;

namespace Apex.System;

public partial class TimeZone
{
    private static readonly ConcurrentDictionary<string, TimeZoneInfo> Zones = new();
    private static readonly Dictionary<string, (string Name, string Short)> Names = new()
    {
        ["GMT"] = ("Greenwich Mean Time", "GMT"),
        ["UTC"] = ("Coordinated Universal Time", "UTC"),
        ["America/New_York"] = ("Eastern Standard Time", "EST"),
        ["America/Detroit"] = ("Eastern Standard Time", "EST"),
        ["America/Toronto"] = ("Eastern Standard Time", "EST"),
        ["America/Chicago"] = ("Central Standard Time", "CST"),
        ["America/Denver"] = ("Mountain Standard Time", "MST"),
        ["America/Phoenix"] = ("Mountain Standard Time", "MST"),
        ["America/Los_Angeles"] = ("Pacific Standard Time", "PST"),
        ["America/Anchorage"] = ("Alaska Standard Time", "AKST"),
        ["Pacific/Honolulu"] = ("Hawaii-Aleutian Standard Time", "HST"),
        ["Europe/London"] = ("Greenwich Mean Time", "GMT"),
        ["Europe/Paris"] = ("Central European Standard Time", "CET"),
        ["Europe/Berlin"] = ("Central European Standard Time", "CET"),
        ["Asia/Kolkata"] = ("India Standard Time", "IST"),
        ["Asia/Tokyo"] = ("Japan Standard Time", "JST"),
        ["Asia/Shanghai"] = ("China Standard Time", "CST"),
        ["Australia/Sydney"] = ("Australian Eastern Standard Time", "AEST"),
    };

    private readonly string id;
    private readonly TimeZoneInfo zone;

    private TimeZone(string id, TimeZoneInfo zone) { this.id = id; this.zone = zone; }

    // Unknown identifiers resolve to GMT, as in Salesforce.
    public static TimeZone getTimeZone(string id)
    {
        if (id != null)
        {
            var custom = Regex.Match(id, @"^GMT([+-])(\d{1,2})(?::?(\d{2}))?$");
            if (custom.Success)
            {
                var hours = int.Parse(custom.Groups[2].Value);
                var minutes = custom.Groups[3].Success ? int.Parse(custom.Groups[3].Value) : 0;
                if (hours <= 14 && minutes < 60 && (hours < 14 || minutes == 0))
                {
                    var span = new TimeSpan(hours, minutes, 0);
                    if (custom.Groups[1].Value == "-") span = -span;
                    var name = "GMT" + Offset(span, ":");
                    return new TimeZone(name, TimeZoneInfo.CreateCustomTimeZone(name, span, name, name));
                }
            }

            var zone = Zones.GetOrAdd(id, ResolveKnown);
            if (zone != null) return new TimeZone(id, zone);
        }

        return new TimeZone("GMT", TimeZoneInfo.Utc);
    }

    private static TimeZoneInfo Resolve(string id)
    {
        if (id is "GMT" or "UTC" or "Etc/GMT" or "Etc/UTC") return TimeZoneInfo.Utc;
        if (id.Length == 0) return null;
        try
        {
            var zone = TimeZoneInfo.FindSystemTimeZoneById(id);
            // .NET matches ids it has already loaded regardless of case; Java does not.
            return zone.Id != id && string.Equals(zone.Id, id, StringComparison.OrdinalIgnoreCase) ? null : zone;
        }
        catch (global::System.Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException or ArgumentException)
        {
            return TimeZoneInfo.TryConvertIanaIdToWindowsId(id, out var windows) ? TimeZoneInfo.FindSystemTimeZoneById(windows) : null;
        }
    }

    internal static string Offset(TimeSpan span, string separator)
    {
        var abs = span.Duration();
        return (span < TimeSpan.Zero ? "-" : "+") + abs.Hours.ToString("00") + separator + abs.Minutes.ToString("00");
    }

    internal TimeSpan OffsetAt(DT utc) => zone.GetUtcOffset(DT.SpecifyKind(utc, DateTimeKind.Utc));
    internal bool IsDaylight(DT utc) => zone.IsDaylightSavingTime(DT.SpecifyKind(utc, DateTimeKind.Utc));

    public string getID() => id;
    public string getId() => id;
    public int getOffset(Datetime date)
    {
        if (date == null) throw new NullPointerException("Null argument for TimeZone.getOffset()");
        return (int)OffsetAt(date.toDateTime()).TotalMilliseconds;
    }

    public string getDisplayName()
    {
        var now = DT.UtcNow;
        return "(GMT" + Offset(OffsetAt(now), ":") + ") " + DisplayName(IsDaylight(now), true) + " (" + id + ")";
    }

    internal string DisplayName(bool daylight, bool full)
    {
        if (Names.TryGetValue(id, out var known))
        {
            if (!daylight) return full ? known.Name : known.Short;
            if (id == "Europe/London") return full ? "British Summer Time" : "BST";
            return full ? known.Name.Replace("Standard", "Daylight") : known.Short.Replace('S', 'D');
        }

        return full ? (daylight ? zone.DaylightName : zone.StandardName) : "GMT" + Offset(zone.BaseUtcOffset, ":");
    }

    public string toString() => id;
    public override string ToString() => id;
    public override bool Equals(object obj) => obj is TimeZone other && other.id == id;
    public override int GetHashCode() => id.GetHashCode();
}

// Java SimpleDateFormat patterns, which Apex Datetime.format uses.
internal static class SimpleDateFormat
{
    private static readonly CultureInfo En = CultureInfo.GetCultureInfo("en-US");

    public static string Format(DT utc, string pattern, TimeZone zone)
    {
        if (pattern == null) throw new NullPointerException("Argument cannot be null.");
        Wide21CCompat.Checked(pattern);
        var offset = zone.OffsetAt(utc);
        var t = utc + offset;
        var sb = new StringBuilder();
        for (var i = 0; i < pattern.Length;)
        {
            var c = pattern[i];
            if (c == '\'')
            {
                if (i + 1 < pattern.Length && pattern[i + 1] == '\'') { sb.Append('\''); i += 2; continue; }
                i++;
                while (i < pattern.Length)
                {
                    if (pattern[i] == '\'')
                    {
                        if (i + 1 < pattern.Length && pattern[i + 1] == '\'') { sb.Append('\''); i += 2; continue; }
                        i++;
                        break;
                    }

                    sb.Append(pattern[i++]);
                }

                continue;
            }

            if (!char.IsAsciiLetter(c)) { sb.Append(c); i++; continue; }
            var n = 1;
            while (i + n < pattern.Length && pattern[i + n] == c) n++;
            i += n;
            sb.Append(Field(c, n, t, utc, offset, zone) ?? throw new StringException("Unrecognized format: " + pattern));
        }

        return sb.ToString();
    }

    private static string Num(int value, int width) => value.ToString(CultureInfo.InvariantCulture).PadLeft(width, '0');

    private static string Field(char c, int n, DT t, DT utc, TimeSpan offset, TimeZone zone)
    {
        var info = En.DateTimeFormat;
        switch (c)
        {
            case 'G': return "AD";
            case 'y': return n == 2 ? Num(t.Year % 100, 2) : Num(t.Year, n);
            case 'Y':
                var weekYear = t.AddDays(6 - (int)t.DayOfWeek).Year;
                return n == 2 ? Num(weekYear % 100, 2) : Num(weekYear, n);
            case 'M':
            case 'L':
                return n >= 4 ? info.GetMonthName(t.Month) : n == 3 ? info.GetAbbreviatedMonthName(t.Month) : Num(t.Month, n);
            case 'w': return Num(Wide13AText.WeekOfYear(t), n);
            case 'W': return Num(((t.Day - 1 + (int)new DT(t.Year, t.Month, 1).DayOfWeek) / 7) + 1, n);
            case 'D': return Num(t.DayOfYear, n);
            case 'd': return Num(t.Day, n);
            case 'F': return Num(((t.Day - 1) / 7) + 1, n);
            case 'E': return n >= 4 ? info.GetDayName(t.DayOfWeek) : info.GetAbbreviatedDayName(t.DayOfWeek);
            case 'u': return Num(t.DayOfWeek == DayOfWeek.Sunday ? 7 : (int)t.DayOfWeek, n);
            case 'a': return t.Hour < 12 ? "AM" : "PM";
            case 'H': return Num(t.Hour, n);
            case 'k': return Num(t.Hour == 0 ? 24 : t.Hour, n);
            case 'K': return Num(t.Hour % 12, n);
            case 'h': return Num(t.Hour % 12 == 0 ? 12 : t.Hour % 12, n);
            case 'm': return Num(t.Minute, n);
            case 's': return Num(t.Second, n);
            case 'S': return Num(t.Millisecond, n);
            case 'z': return (n < 4 ? zone.ShortName(utc) : null) ?? (n >= 4 ? Wide21CCompat.ZoneName(zone.getID()) : null) ?? zone.DisplayName(zone.IsDaylight(utc), n >= 4);
            case 'Z': return TimeZone.Offset(offset, "");
            case 'X':
                if (offset == TimeSpan.Zero) return "Z";
                return n == 1 ? TimeZone.Offset(offset, "").Substring(0, 3) : TimeZone.Offset(offset, n >= 3 ? ":" : "");
            default: return null;
        }
    }
}

public sealed partial class Datetime
{
    public static Datetime newInstance(int year, int month, int day) => UserClock.FromLocal(newInstanceGmt(year, month, day));
    public static Datetime valueOf(object value) => ApexBoxing.Unbox(value) switch
    {
        null => null,
        Datetime dt => dt,
        Date d => d.toDatetime(),
        long ms => newInstance(ms),
        int ms => newInstance(ms),
        _ => valueOf(Convert.ToString(value, CultureInfo.InvariantCulture))
    };
    public static Datetime valueOfGmt(object value) => valueOf(value);
    public int dayOfYear() => Local.DayOfYear;
    public int dayOfYearGmt() => value.DayOfYear;
    public bool isSameDay(Datetime other) => Wide13AText.Arg(other) != null && Local.Date == other.Local.Date;
    public string format(string pattern, string timezone) => SimpleDateFormat.Format(value, pattern, TimeZone.getTimeZone(timezone));
}
