using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using ClrDate = System.DateTime;

namespace Apex.System;

// Escaping, HTML stripping and date parsing as the org does them.
public static class Wide14MCompat
{
    private const string EntityNames = "AElig Aacute Acirc Agrave Alpha Aring Atilde Auml Beta Ccedil Chi Dagger Delta ETH Eacute Ecirc Egrave Epsilon Eta Euml Gamma Iacute Icirc Igrave Iota Iuml Kappa Lambda Mu Ntilde Nu OElig Oacute Ocirc Ograve Omega Omicron Oslash Otilde Ouml Phi Pi Prime Psi Rho Scaron Sigma THORN Tau Theta Uacute Ucirc Ugrave Upsilon Uuml Xi Yacute Yuml Zeta aacute acirc acute aelig agrave alefsym alpha and ang aring asymp atilde auml bdquo beta brvbar bull cap ccedil cedil cent chi circ clubs cong copy crarr cup curren dArr dagger darr deg delta diams divide eacute ecirc egrave empty emsp ensp epsilon equiv eta eth euml euro exist fnof forall frac12 frac14 frac34 frasl gamma ge hArr harr hearts hellip iacute icirc iexcl igrave image infin int iota iquest isin iuml kappa lArr lambda lang laquo larr lceil ldquo le lfloor lowast loz lrm lsaquo lsquo macr mdash micro middot minus mu nabla nbsp ndash ne ni not notin nsub ntilde nu oacute ocirc oelig ograve oline omega omicron oplus or ordf ordm oslash otilde otimes ouml para part permil perp phi pi piv plusmn pound prime prod prop psi rArr radic rang raquo rarr rceil rdquo real reg rfloor rho rlm rsaquo rsquo sbquo scaron sdot sect shy sigma sigmaf sim spades sub sube sum sup sup1 sup2 sup3 supe szlig tau there4 theta thetasym thinsp thorn tilde times trade uArr uacute uarr ucirc ugrave uml upsih upsilon uuml weierp xi yacute yen yuml zeta zwj zwnj";

    private static readonly Dictionary<char, string> Entities = BuildEntities();

    private static Dictionary<char, string> BuildEntities()
    {
        var map = new Dictionary<char, string>();
        foreach (var name in EntityNames.Split(' '))
        {
            var decoded = global::System.Net.WebUtility.HtmlDecode("&" + name + ";");
            if (decoded.Length == 1) map[decoded[0]] = "&" + name + ";";
        }
        return map;
    }

    internal static string EscapeHtml(string value, bool html4)
    {
        if (value == null) return string.Empty;
        var b = new StringBuilder(value.Length);
        foreach (var c in value)
        {
            switch (c)
            {
                case '&': b.Append("&amp;"); break;
                case '<': b.Append("&lt;"); break;
                case '>': b.Append("&gt;"); break;
                case '"': b.Append("&quot;"); break;
                case '\'': b.Append("&#39;"); break;
                default:
                    if (c > 127 && (html4 || c <= 255) && Entities.TryGetValue(c, out var e)) b.Append(e);
                    else b.Append(c);
                    break;
            }
        }
        return b.ToString();
    }

    private static readonly Regex XmlEntity = new(@"&(lt|gt|amp|quot|apos|#[0-9]+|#[xX][0-9a-fA-F]+);", RegexOptions.Compiled);

    internal static string UnescapeXml(string value)
    {
        if (value == null) return string.Empty;
        if (value.IndexOf('&') < 0) return value;
        return XmlEntity.Replace(value, m =>
        {
            var body = m.Groups[1].Value;
            switch (body)
            {
                case "lt": return "<";
                case "gt": return ">";
                case "amp": return "&";
                case "quot": return "\"";
                case "apos": return "'";
            }
            var hex = body[1] is 'x' or 'X';
            if (!int.TryParse(body.Substring(hex ? 2 : 1), hex ? NumberStyles.AllowHexSpecifier : NumberStyles.None, CultureInfo.InvariantCulture, out var cp) || cp < 0 || cp > 0x10FFFF) return m.Value;
            return cp <= 0xFFFF ? ((char)cp).ToString() : char.ConvertFromUtf32(cp);
        });
    }

    internal static string EscapeCode(string value, bool ecma)
    {
        if (value == null) return ecma ? string.Empty : null;
        var b = new StringBuilder(value.Length);
        foreach (var c in value)
        {
            switch (c)
            {
                case '\\': b.Append("\\\\"); break;
                case '"': b.Append("\\\""); break;
                case '\n': b.Append("\\n"); break;
                case '\r': b.Append("\\r"); break;
                case '\t': b.Append("\\t"); break;
                case '\b': b.Append("\\b"); break;
                case '\f': b.Append("\\f"); break;
                case '\'' when ecma: b.Append("\\'"); break;
                case '/' when ecma: b.Append("\\/"); break;
                case '<' when ecma: b.Append("\\x3c"); break;
                case '>' when ecma: b.Append("\\x3e"); break;
                default:
                    if (c < 32 || c > 127) b.Append("\\u").Append(((int)c).ToString("X4", CultureInfo.InvariantCulture));
                    else b.Append(c);
                    break;
            }
        }
        return b.ToString();
    }

    internal static string UnescapeCode(string value)
    {
        if (value == null || value.IndexOf('\\') < 0) return value;
        var b = new StringBuilder(value.Length);
        for (var i = 0; i < value.Length; i++)
        {
            var c = value[i];
            if (c != '\\') { b.Append(c); continue; }
            if (++i == value.Length) break;
            c = value[i];
            switch (c)
            {
                case 'n': b.Append('\n'); break;
                case 'r': b.Append('\r'); break;
                case 't': b.Append('\t'); break;
                case 'b': b.Append('\b'); break;
                case 'f': b.Append('\f'); break;
                case 'u':
                    var j = i;
                    while (j < value.Length && value[j] == 'u') j++;
                    if (j + 4 <= value.Length && int.TryParse(value.AsSpan(j, 4), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var code))
                    {
                        b.Append((char)code);
                        i = j + 3;
                    }
                    else b.Append(c);
                    break;
                case >= '0' and <= '7':
                    var octal = c - '0';
                    var max = c <= '3' ? 2 : 1;
                    while (max-- > 0 && i + 1 < value.Length && value[i + 1] is >= '0' and <= '7') octal = octal * 8 + (value[++i] - '0');
                    b.Append((char)octal);
                    break;
                default: b.Append(c); break;
            }
        }
        return b.ToString();
    }

    // Opening tags that separate text.
    private static readonly HashSet<string> Blocks = new(StringComparer.OrdinalIgnoreCase)
    {
        "address", "aside", "blockquote", "br", "canvas", "dd", "div", "dt", "fieldset", "figcaption", "figure", "footer", "form",
        "h1", "h2", "h3", "h4", "h5", "h6", "header", "hgroup", "hr", "li", "nav", "noscript", "ol", "p", "pre", "section",
        "table", "td", "tr", "ul", "video"
    };

    private static readonly Regex AnyEntity = new(@"&(#[0-9]+|#[xX][0-9a-fA-F]+|[A-Za-z][A-Za-z0-9]*);", RegexOptions.Compiled);

    private static string Decode(string text) => text.IndexOf('&') < 0 ? text : AnyEntity.Replace(text, m =>
    {
        var body = m.Groups[1].Value;
        if (body == "apos") return "'";
        if (body[0] == '#') return Wide4AHtml.Unescape(m.Value, true);
        return global::System.Net.WebUtility.HtmlDecode(m.Value);
    });

    internal static string StripHtml(string html)
    {
        if (html == null) return null;
        var b = new StringBuilder(html.Length);
        var keep = false; // The last space came from a non-breaking space.

        void Space(bool hard)
        {
            if (b.Length == 0) { if (hard) { b.Append(' '); keep = true; } return; }
            if (b[^1] == ' ') { keep |= hard; return; }
            b.Append(' ');
            keep = hard;
        }

        void Text(int from, int to)
        {
            if (to <= from) return;
            foreach (var c in Decode(html.Substring(from, to - from)))
            {
                if (c == '\u00a0') Space(true);
                else if (c is ' ' or '\t' or '\n' or '\r' or '\f') Space(false);
                else b.Append(c);
            }
        }

        int i = 0, start = 0, n = html.Length;
        while (i < n)
        {
            if (html[i] != '<' || i + 1 == n) { i++; continue; }
            var next = html[i + 1];
            if (!(char.IsAsciiLetter(next) || next is '/' or '!' or '?')) { i++; continue; }
            Text(start, i);
            if (string.CompareOrdinal(html, i, "<!--", 0, 4) == 0)
            {
                var close = html.IndexOf("-->", i + 4, StringComparison.Ordinal);
                i = start = close < 0 ? n : close + 3;
                continue;
            }
            var closing = next == '/';
            var nameStart = i + (closing ? 2 : 1);
            var nameEnd = nameStart;
            while (nameEnd < n && (char.IsAsciiLetterOrDigit(html[nameEnd]) || html[nameEnd] is '-' or ':')) nameEnd++;
            var name = html.Substring(nameStart, nameEnd - nameStart);
            var end = nameEnd;
            var quote = '\0';
            for (; end < n; end++)
            {
                var c = html[end];
                if (quote != '\0') { if (c == quote) quote = '\0'; }
                else if (c == '>') break;
                else if (c is '"' or '\'' && name.Length > 0) quote = c;
            }
            if (end >= n) { i = start = n; break; }
            i = start = end + 1;
            if (closing) continue;
            if (name.Equals("script", StringComparison.OrdinalIgnoreCase) || name.Equals("style", StringComparison.OrdinalIgnoreCase))
            {
                var close = html.IndexOf("</" + name, i, StringComparison.OrdinalIgnoreCase);
                i = start = close < 0 ? n : close;
            }
            else if (Blocks.Contains(name)) Space(false);
        }
        Text(start, n);
        if (b.Length > 0 && b[^1] == ' ' && !keep) b.Length--;
        return b.ToString();
    }

    private const string DayPart = @"\s*([0-9]{1,4})/([0-9]{1,4})/([0-9]{1,4})";
    private static readonly Regex ShortDay = new("^" + DayPart + @"\z", RegexOptions.Compiled);
    private static readonly Regex ShortMoment = new("^" + DayPart + @",\s*([0-9]{1,4}):([0-9]{1,4})\s+([AaPp][Mm])\z", RegexOptions.Compiled);
    private static readonly Regex LegacyMoment = new("^" + DayPart + @"\s+([0-9]{1,4}):([0-9]{1,4})\s+([AaPp][Mm])\z", RegexOptions.Compiled);
    private static readonly Regex IsoDay = new(@"^\s*([0-9]{1,9})-([0-9]{1,9})-([0-9]{1,9})", RegexOptions.Compiled);

    private static int Num(Match m, int g) => int.Parse(m.Groups[g].Value, CultureInfo.InvariantCulture);

    private static bool Valid(int y, int mo, int d) => mo is >= 1 and <= 12 && d >= 1 && d <= ClrDate.DaysInMonth(y, mo);

    private static bool Day(Match m, out ClrDate day)
    {
        day = default;
        if (!m.Success) return false;
        int mo = Num(m, 1), d = Num(m, 2), y = Num(m, 3);
        if (y < 100) y += y < 60 ? 2000 : 1900;
        if (y is < 1700 or > 4000 || !Valid(y, mo, d)) return false;
        day = new ClrDate(y, mo, d);
        return true;
    }

    internal static Date ParseDate(string value)
    {
        if (value == null) throw new NullPointerException("Argument cannot be null.");
        return Wide17CLocale.ParseDate(value) ?? (Day(ShortDay.Match(value), out var day) ? new Date(day) : throw new TypeException("Invalid date: " + value));
    }

    internal static Datetime ParseDatetime(string value) => Wide17CLocale.ParseMoment(value) ?? ParseMoment(ShortMoment, value);

    public static Datetime ParseLegacyDatetime(string value) => ParseMoment(LegacyMoment, value);

    private static Datetime ParseMoment(Regex shape, string value)
    {
        if (value == null) throw new NullPointerException("Argument cannot be null.");
        var m = shape.Match(value);
        if (Day(m, out var day))
        {
            int h = Num(m, 4), min = Num(m, 5);
            if (h <= 12 && min <= 59)
            {
                h = h % 12 + (char.ToUpperInvariant(m.Groups[6].Value[0]) == 'P' ? 12 : 0);
                return UserClock.FromLocal(new Datetime(day.AddHours(h).AddMinutes(min)));
            }
        }
        throw new TypeException("Invalid date/time: " + value);
    }

    internal static Date DateValue(string value)
    {
        if (ParsedDates.IsIso(value)) return Date.valueOf(value);
        var m = IsoDay.Match(value);
        if (m.Success)
        {
            int y = Num(m, 1), mo = Num(m, 2), d = Num(m, 3);
            if (y is >= 1 and <= 9999)
            {
                if (Valid(y, mo, d)) return new Date(new ClrDate(y, mo, d));
            }
            else if (y > 9999 && Valid(2000 + y % 400, mo, d)) return Date.newInstance(y, mo, d);
        }
        throw new TypeException("Invalid date: " + value);
    }

    internal static Date DateValue(object value)
    {
        if (value is string text && !(text.Length >= 10 && IsoDay.Match(text) is { Success: true, Length: 10 }))
            throw new TypeException("Invalid date: " + text);
        return Date.valueOf(value);
    }

    private static string Clock(Datetime t, bool seconds, string gap = ", ")
    {
        var h = t.hour();
        var s = OrgCCompat.DateText(t.date()) + gap + (h % 12 == 0 ? 12 : h % 12) + ":" + t.minute().ToString("00", CultureInfo.InvariantCulture);
        if (seconds) s += ":" + t.second().ToString("00", CultureInfo.InvariantCulture);
        return s + (h < 12 ? " AM" : " PM");
    }

    // Datetime.format() uses the short US form.
    public static string DatetimeText(Datetime value) =>
        Wide17CLocale.MomentText(value, false) ?? Clock(value ?? throw new NullPointerException("Attempt to de-reference a null object"), false);

    public static string LegacyDatetimeText(Datetime value) =>
        Clock(value ?? throw new NullPointerException("Attempt to de-reference a null object"), false, " ");

    public static string LegacyDatetimeLongText(Datetime value) =>
        Clock(value ?? throw new NullPointerException("Attempt to de-reference a null object"), true, " ") + " " + ApexStdlib.apexFormat(value, "z");

    internal static string DatetimeLongText(Datetime value) =>
        Wide17CLocale.MomentText(value, true) ?? Clock(value, true) + " " + ApexStdlib.apexFormat(value, "z");
}
