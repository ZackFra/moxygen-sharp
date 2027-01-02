using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using ClrDate = System.DateTime;

namespace Apex.System;

// Date.format(), Datetime.format() and their parsers follow the running user's locale.
internal static class Wide17CLocale
{
    // locale ~ date ~ short moment ~ long moment ~ am/pm ~ name of GMT. '@' stands for the date.
    private const string Table = @"
en_GB~dd/MM/yyyy~@, HH:mm~@, HH:mm:ss z~~
en_CA~yyyy-MM-dd~@, h:mm a~@, h:mm:ss a z~a.m./p.m.~
en_AU~d/M/yyyy~@, h:mm a~@, h:mm:ss a z~am/pm~
en_IN~dd/MM/yyyy~@, h:mm a~@, h:mm:ss a z~am/pm~
fr_FR~dd/MM/yyyy~@ HH:mm~@ HH:mm:ss z~~UTC
fr_CA~yyyy-MM-dd~@ HH 'h' mm~@ HH 'h' mm 'min' ss 's' z~~UTC
de_DE~dd.MM.yyyy~@, HH:mm~@, HH:mm:ss z~~
de_CH~dd.MM.yyyy~@, HH:mm~@, HH:mm:ss z~~
es_ES~d/M/yyyy~@, H:mm~@, H:mm:ss z~~
es_MX~dd/MM/yyyy~@, HH:mm~@, HH:mm:ss z~~
it_IT~dd/MM/yyyy~@, HH:mm~@, HH:mm:ss z~~
pt_BR~dd/MM/yyyy~@ HH:mm~@ HH:mm:ss z~~
pt_PT~dd/MM/yyyy~@, HH:mm~@, HH:mm:ss z~~
nl_NL~dd-MM-yyyy~@ HH:mm~@ HH:mm:ss z~~
ja_JP~yyyy/MM/dd~@ H:mm~@ H:mm:ss z~~
zh_CN~yyyy/M/d~@ HH:mm~@ z HH:mm:ss~~
zh_TW~yyyy/M/d~@ ah:mm~@ ah:mm:ss [z]~~
ko_KR~yyyy. M. d.~@ a h:mm~@ a h시 m분 s초 z~~
ru_RU~dd.MM.yyyy~@, HH:mm~@, HH:mm:ss z~~
pl_PL~d.MM.yyyy~@, HH:mm~@, HH:mm:ss z~~
sv_SE~yyyy-MM-dd~@ HH:mm~@ HH:mm:ss z~~
da_DK~dd.MM.yyyy~@ HH.mm~@ HH.mm.ss z~~
fi_FI~d.M.yyyy~@ H.mm~@ H.mm.ss z~~UTC
no_NO~dd.MM.yyyy~@, HH:mm~@, HH:mm:ss z~~
tr_TR~d.MM.yyyy~@ HH:mm~@ HH:mm:ss z~~
cs_CZ~dd.MM.yyyy~@ H:mm~@ H:mm:ss z~~
en_IE~dd/MM/yyyy~@, HH:mm~@, HH:mm:ss z~~
en_NZ~d/MM/yyyy~@, h:mm a~@, h:mm:ss a z~am/pm~
en_ZA~yyyy/MM/dd~@, HH:mm~@, HH:mm:ss z~~
en_SG~d/M/yyyy~@, h:mm a~@, h:mm:ss a z~am/pm~
de_AT~dd.MM.yyyy~@, HH:mm~@, HH:mm:ss z~~
fr_BE~d/MM/yyyy~@ HH:mm~@ HH:mm:ss z~~UTC
nl_BE~d/MM/yyyy~@ HH:mm~@ HH:mm:ss z~~
es_AR~d/M/yyyy~@, HH:mm~@, HH:mm:ss z~~
es_CO~d/MM/yyyy~@, h:mm a~@, h:mm:ss a z~~
hu_HU~yyyy. MM. dd.~@ H:mm~@ H:mm:ss z~~
ro_RO~dd.MM.yyyy~@, HH:mm~@, HH:mm:ss z~~
el_GR~d/M/yyyy~@, h:mm a~@, h:mm:ss a z~~
th_TH~d/M/yyyy~@ HH:mm~@ H นาฬิกา mm นาที ss วินาที z~~
in_ID~dd/MM/yyyy~@ HH.mm~@ HH.mm.ss z~~
vi_VN~dd/MM/yyyy~HH:mm, @~HH:mm:ss z, @~~
iw_IL~d.M.yyyy~@, H:mm~@, HH:mm:ss z~~
uk_UA~dd.MM.yyyy~@, HH:mm~@, HH:mm:ss z~~
hr_HR~dd. MM. yyyy.~@ HH:mm~@ HH:mm:ss z~~
sk_SK~d. M. yyyy~@ H:mm~@ H:mm:ss z~~
bg_BG~d.MM.yyyy г.~@, H:mm ч.~@, H:mm:ss ч. z~~Гринуич";

    private sealed class Shape
    {
        public string Day, Short, Long, Am, Pm, Gmt;
        public Regex DayRx, ShortRx;
    }

    private static readonly Dictionary<string, string[]> Rows = Table.Split('\n', StringSplitOptions.RemoveEmptyEntries)
        .Select(l => l.Trim().Split('~')).ToDictionary(r => r[0], r => r, StringComparer.OrdinalIgnoreCase);
    private static readonly ConcurrentDictionary<string, Shape> Cache = new();
    private static readonly Regex Token = new(@"'[^']*'|yyyy|MM?|dd?|HH?|hh?|mm?|ss?|a|z|.", RegexOptions.Compiled | RegexOptions.Singleline);

    private static CultureInfo Culture(string tag)
    {
        tag = tag.Replace('_', '-');
        if (tag.StartsWith("iw")) tag = "he" + tag[2..];
        if (tag.StartsWith("in")) tag = "id" + tag[2..];
        if (tag.StartsWith("no")) tag = "nb" + tag[2..];
        try { return CultureInfo.GetCultureInfo(tag); }
        catch (CultureNotFoundException) { return null; }
    }

    private static Shape Current()
    {
        var locale = UserInfo.getLocale();
        if (string.IsNullOrEmpty(locale) || locale == "en_US") return null;
        var language = UserInfo.getLanguage() ?? "en_US";
        return Cache.GetOrAdd(locale + "|" + language, _ => Build(locale, language));
    }

    private static Shape Build(string locale, string language)
    {
        var s = new Shape { Am = "AM", Pm = "PM" };
        if (Rows.TryGetValue(locale, out var r))
        {
            (s.Day, s.Short, s.Long, s.Gmt) = (r[1], r[2], r[3], r[5]);
            if (r[4].Length > 0) (s.Am, s.Pm) = (r[4].Split('/')[0], r[4].Split('/')[1]);
        }
        else
        {
            var f = Culture(locale)?.DateTimeFormat;
            if (f == null) return null;
            static string Norm(string p) => Regex.Replace(Regex.Replace(p, @"y+", "yyyy"), "tt", "a").Replace('\u202f', ' ').Replace('\u00a0', ' ');
            s.Day = Norm(f.ShortDatePattern);
            s.Short = "@ " + Norm(f.ShortTimePattern);
            s.Long = "@ " + Norm(f.LongTimePattern) + " z";
            s.Gmt = "";
            if (s.Day == "M/d/yyyy" || !Regex.IsMatch(s.Day, @"^(yyyy|MM?|dd?|[-./, ])+$")) return null;
        }
        if (r?[4] is null or "" && !language.StartsWith("en", StringComparison.OrdinalIgnoreCase) && Culture(language)?.DateTimeFormat is { AMDesignator.Length: > 0 } names)
            (s.Am, s.Pm) = (names.AMDesignator, names.PMDesignator);
        s.DayRx = Compile(s.Day, s);
        s.ShortRx = Compile(s.Short.Replace("@", s.Day), s);
        return s;
    }

    private static Regex Compile(string pattern, Shape s)
    {
        var sb = new StringBuilder(@"^\s*");
        foreach (Match m in Token.Matches(pattern))
        {
            var t = m.Value;
            sb.Append(t[0] switch
            {
                'y' => @"(?<y>[0-9]{1,4})",
                'M' => @"(?<M>[0-9]{1,4})",
                'd' => @"(?<d>[0-9]{1,4})",
                'H' or 'h' => "(?<" + t[0] + ">[0-9]{1,4})",
                'm' => @"(?<m>[0-9]{1,4})",
                'a' => "(?<a>" + Regex.Escape(s.Am) + "|" + Regex.Escape(s.Pm) + ")",
                ' ' => @"\s+",
                '\'' => Regex.Escape(t.Trim('\'')),
                _ => Regex.Escape(t)
            });
        }
        return new Regex(sb + @"\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    }

    private static string Render(string pattern, Shape s, int y, int mo, int d, int h = 0, int mi = 0, int sec = 0, string zone = null)
    {
        static string N(int v, string t) => v.ToString(t.Length == 2 ? "00" : "0", CultureInfo.InvariantCulture);
        return Token.Replace(pattern, m => m.Value[0] switch
        {
            'y' => y.ToString(CultureInfo.InvariantCulture),
            'M' => N(mo, m.Value),
            'd' => N(d, m.Value),
            'H' => N(h, m.Value),
            'h' => N(h % 12 == 0 ? 12 : h % 12, m.Value),
            'm' => N(mi, m.Value),
            's' => N(sec, m.Value),
            'a' => h < 12 ? s.Am : s.Pm,
            'z' => zone,
            '\'' => m.Value.Trim('\''),
            _ => m.Value
        });
    }

    internal static string DateText(Date value) =>
        value != null && Current() is { } s ? Render(s.Day, s, value.year(), value.month(), value.day()) : null;

    internal static string MomentText(Datetime t, bool seconds)
    {
        if (t == null || Current() is not { } s) return null;
        return Render((seconds ? s.Long : s.Short).Replace("@", s.Day), s, t.year(), t.month(), t.day(), t.hour(), t.minute(), t.second(), seconds ? Zone(t, s) : null);
    }

    private static string Zone(Datetime t, Shape s)
    {
        var z = ApexStdlib.apexFormat(t, "z");
        var name = s.Gmt.Length > 0 ? s.Gmt : "GMT";
        if (z == "GMT") return name;
        if (s.Gmt != "UTC" && !z.StartsWith("GMT")) return z;
        var offset = UserInfo.getTimeZone().getOffset(t) / 60000;
        if (offset == 0) return name;
        var abs = global::System.Math.Abs(offset);
        return name + (offset < 0 ? "-" : "+") + abs / 60 + (abs % 60 == 0 ? "" : ":" + (abs % 60).ToString("00"));
    }

    private static int Num(Match m, string g) => int.Parse(m.Groups[g].Value, CultureInfo.InvariantCulture);

    private static bool Day(Match m, out ClrDate day)
    {
        day = default;
        if (!m.Success) return false;
        int y = Num(m, "y"), mo = Num(m, "M"), d = Num(m, "d");
        if (y < 100) y += y < 60 ? 2000 : 1900;
        if (y is < 1700 or > 4000 || mo is < 1 or > 12 || d < 1 || d > ClrDate.DaysInMonth(y, mo)) return false;
        day = new ClrDate(y, mo, d);
        return true;
    }

    internal static Date ParseDate(string value)
    {
        if (value == null || Current() is not { } s) return null;
        return Day(s.DayRx.Match(value), out var day) ? new Date(day) : throw new TypeException("Invalid date: " + value);
    }

    internal static Datetime ParseMoment(string value)
    {
        if (value == null || Current() is not { } s) return null;
        var m = s.ShortRx.Match(value);
        if (Day(m, out var day))
        {
            var twelve = m.Groups["h"].Success;
            int h = Num(m, twelve ? "h" : "H"), mi = Num(m, "m");
            if (mi <= 59 && h <= (twelve ? 12 : 23))
            {
                if (twelve) h = h % 12 + (string.Equals(m.Groups["a"].Value, s.Pm, StringComparison.OrdinalIgnoreCase) ? 12 : 0);
                return UserClock.FromLocal(new Datetime(day.AddHours(h).AddMinutes(mi)));
            }
        }
        throw new TypeException("Invalid date/time: " + value);
    }

    private static readonly NumberFormatInfo SouthAfrica = new() { NumberGroupSeparator = "\u00a0", NumberDecimalSeparator = ",", NegativeSign = "-", NumberGroupSizes = new[] { 3 } };

    internal static NumberFormatInfo Numbers(string locale) => locale == "en_ZA" ? SouthAfrica : null;
}
