using global::System.Globalization;
using global::System.Net;
using global::System.Numerics;
using global::System.Text.RegularExpressions;

namespace Apex.System;

// FIPS 202 SHA-3. The platform implementation is unavailable on many hosts.
internal static class Sha3
{
    private static readonly ulong[] Rounds =
    {
        0x0000000000000001, 0x0000000000008082, 0x800000000000808A, 0x8000000080008000,
        0x000000000000808B, 0x0000000080000001, 0x8000000080008081, 0x8000000000008009,
        0x000000000000008A, 0x0000000000000088, 0x0000000080008009, 0x000000008000000A,
        0x000000008000808B, 0x800000000000008B, 0x8000000000008089, 0x8000000000008003,
        0x8000000000008002, 0x8000000000000080, 0x000000000000800A, 0x800000008000000A,
        0x8000000080008081, 0x8000000000008080, 0x0000000080000001, 0x8000000080008008
    };

    private static readonly int[] Rotations = { 0, 1, 62, 28, 27, 36, 44, 6, 55, 20, 3, 10, 43, 25, 39, 41, 45, 15, 21, 8, 18, 2, 61, 56, 14 };

    public static byte[] Hash(byte[] input, int bits)
    {
        var size = bits / 8;
        var rate = 200 - 2 * size;
        var padded = new byte[(input.Length / rate + 1) * rate];
        Buffer.BlockCopy(input, 0, padded, 0, input.Length);
        padded[input.Length] ^= 0x06;
        padded[^1] ^= 0x80;
        var state = new ulong[25];
        for (var block = 0; block < padded.Length; block += rate)
        {
            for (var i = 0; i < rate / 8; i++) state[i] ^= global::System.Buffers.Binary.BinaryPrimitives.ReadUInt64LittleEndian(padded.AsSpan(block + i * 8));
            Permute(state);
        }

        var output = new byte[64];
        for (var i = 0; i < 8; i++) global::System.Buffers.Binary.BinaryPrimitives.WriteUInt64LittleEndian(output.AsSpan(i * 8), state[i]);
        return output[..size];
    }

    private static void Permute(ulong[] a)
    {
        var c = new ulong[5];
        var b = new ulong[25];
        foreach (var round in Rounds)
        {
            for (var x = 0; x < 5; x++) c[x] = a[x] ^ a[x + 5] ^ a[x + 10] ^ a[x + 15] ^ a[x + 20];
            for (var x = 0; x < 5; x++)
            {
                var d = c[(x + 4) % 5] ^ BitOperations.RotateLeft(c[(x + 1) % 5], 1);
                for (var y = 0; y < 25; y += 5) a[y + x] ^= d;
            }

            for (var x = 0; x < 5; x++)
                for (var y = 0; y < 5; y++)
                    b[y + 5 * ((2 * x + 3 * y) % 5)] = BitOperations.RotateLeft(a[x + 5 * y], Rotations[x + 5 * y]);
            for (var y = 0; y < 25; y += 5)
                for (var x = 0; x < 5; x++)
                    a[y + x] = b[y + x] ^ (~b[y + (x + 1) % 5] & b[y + (x + 2) % 5]);
            a[0] ^= round;
        }
    }
}

public class UUID
{
    private readonly ulong high;
    private readonly ulong low;
    private readonly string value;

    private UUID(ulong high, ulong low)
    {
        this.high = high;
        this.low = low;
        var hex = high.ToString("x16") + low.ToString("x16");
        value = $"{hex[..8]}-{hex[8..12]}-{hex[12..16]}-{hex[16..20]}-{hex[20..]}";
    }

    public static UUID randomUUID() => fromString(Guid.NewGuid().ToString());

    public static UUID fromString(string value)
    {
        if (value == null) throw new NullPointerException("Argument cannot be null");
        var parts = value.Split('-');
        if (value.Length > 36 || parts.Length != 5) throw new IllegalArgumentException("Invalid UUID string: " + value);
        var n = parts.Select(Part).ToArray();
        var high = ((n[0] & 0xffffffff) << 32) | ((n[1] & 0xffff) << 16) | (n[2] & 0xffff);
        var low = ((n[3] & 0xffff) << 48) | (n[4] & 0xffffffffffff);
        return new UUID(high, low);
    }

    private static ulong Part(string part)
    {
        if (part.Length == 0) throw new IllegalArgumentException("For input string: \"\" under radix 16");
        ulong result = 0;
        for (var i = 0; i < part.Length; i++)
        {
            if (!Uri.IsHexDigit(part[i])) throw new IllegalArgumentException($"Error at index {i} in: \"{part}\"");
            result = unchecked(result * 16 + (ulong)Uri.FromHex(part[i]));
        }

        return result;
    }

    public override string ToString() => value;
    public string toString() => value;
    public bool equals(object other) => Equals(other);
    public int hashCode() => GetHashCode();
    public override bool Equals(object obj) => obj is UUID other && high == other.high && low == other.low;
    public override int GetHashCode()
    {
        var mixed = high ^ low;
        return unchecked((int)(mixed >> 32) ^ (int)mixed);
    }
}

// Keeps the components as written, the way Apex reports them.
public class Url
{
    private static readonly Regex Scheme = new(@"^([A-Za-z][A-Za-z0-9+.\-]*):");
    private string protocol, authority, userInfo, host = "", path = "", query, fragment;
    private int port = -1;

    private Url() { }

    public Url(string spec)
    {
        if (spec == null) throw new NullPointerException("Argument cannot be null.");
        Check(spec);
        var m = Scheme.Match(spec);
        if (!m.Success) throw new StringException("no protocol: " + spec);
        protocol = m.Groups[1].Value;
        Parse(spec.Substring(m.Length));
    }

    public Url(Url context, string spec)
    {
        if (spec == null) throw new NullPointerException("Argument cannot be null.");
        Check(spec);
        var m = Scheme.Match(spec);
        if (m.Success)
        {
            protocol = m.Groups[1].Value;
            Parse(spec.Substring(m.Length));
            return;
        }

        if (context == null) throw new StringException("no protocol: " + spec);
        protocol = context.protocol;
        if (spec.StartsWith("//", StringComparison.Ordinal))
        {
            Parse(spec);
            return;
        }

        authority = context.authority; userInfo = context.userInfo; host = context.host; port = context.port;
        ParseFile(spec);
        if (path.Length == 0)
        {
            path = context.path;
            query ??= context.query;
        }
        else if (!path.StartsWith('/'))
        {
            var cut = context.path.LastIndexOf('/');
            path = Normalize((cut < 0 ? "/" : context.path.Substring(0, cut + 1)) + path);
        }
        else path = Normalize(path);
    }

    public Url(string protocol, string host, string file) : this(protocol, host, -1, file) { }

    public Url(string protocol, string host, int port, string file)
    {
        this.protocol = protocol ?? throw new NullPointerException("Argument cannot be null.");
        this.host = host ?? "";
        this.port = port;
        authority = port == -1 ? this.host : this.host + ":" + port;
        ParseFile(file ?? "");
    }

    private static void Check(string spec)
    {
        for (var i = 0; i < spec.Length; i++)
        {
            if (char.IsWhiteSpace(spec[i]) || char.IsControl(spec[i]) || "\"<>\\^`{|}".IndexOf(spec[i]) >= 0)
                throw new StringException($"Illegal character in path at index {i}: {spec}");
        }
    }

    private void Parse(string rest)
    {
        if (rest.StartsWith("//", StringComparison.Ordinal))
        {
            var end = rest.IndexOfAny(new[] { '/', '?', '#' }, 2);
            if (end < 0) end = rest.Length;
            authority = rest.Substring(2, end - 2);
            rest = rest.Substring(end);
            var at = authority.LastIndexOf('@');
            if (at >= 0) userInfo = authority.Substring(0, at);
            host = authority.Substring(at + 1);
            var colon = host.LastIndexOf(':');
            if (colon > host.LastIndexOf(']'))
            {
                var digits = host.Substring(colon + 1);
                host = host.Substring(0, colon);
                if (digits.Length > 0 && !int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out port))
                    throw new StringException("For input string: \"" + digits + "\"");
            }
        }

        ParseFile(rest);
    }

    private void ParseFile(string file)
    {
        var hash = file.IndexOf('#');
        if (hash >= 0) { fragment = file.Substring(hash + 1); file = file.Substring(0, hash); }
        var mark = file.IndexOf('?');
        if (mark >= 0) { query = file.Substring(mark + 1); file = file.Substring(0, mark); }
        path = file;
    }

    private static string Normalize(string value)
    {
        var segments = value.Split('/');
        var kept = new global::System.Collections.Generic.List<string>();
        for (var i = 1; i < segments.Length; i++)
        {
            var s = segments[i];
            if (s == "..") { if (kept.Count > 0) kept.RemoveAt(kept.Count - 1); }
            else if (s != ".") { kept.Add(s); continue; }
            if (i == segments.Length - 1) kept.Add("");
        }

        return "/" + string.Join("/", kept);
    }

    public static Url getOrgDomainUrl() => new("https://moxygen-sharp.my.salesforce.com");
    public static Url getSalesforceBaseUrl() => getOrgDomainUrl();
    public static Url getCurrentRequestUrl()
    {
        var page = ApexPages.CurrentPage?.getUrl();
        return string.IsNullOrEmpty(page) ? getOrgDomainUrl() : new(page.StartsWith("http", StringComparison.OrdinalIgnoreCase) ? page : "https://moxygen-sharp.my.salesforce.com" + (page.StartsWith('/') ? "" : "/") + page);
    }
    public string getHost() => host;
    public string getPath() => path;
    public string getProtocol() => protocol;
    public string getFile() => query == null ? path : path + "?" + query;
    public int getPort() => port;
    public string getQuery() => query;
    public string getRef() => fragment;
    public string getUserInfo() => userInfo;
    public string getAuthority() => authority;
    public int getDefaultPort() => protocol.ToLowerInvariant() switch { "http" => 80, "https" => 443, "ftp" => 21, _ => -1 };

    public bool sameFile(Url other)
    {
        if (other == null) throw new NullPointerException(ApexExceptions.NullMessage);
        if (!string.Equals(protocol, other.protocol, StringComparison.OrdinalIgnoreCase) || getFile() != other.getFile()) return false;
        var mine = port == -1 ? getDefaultPort() : port;
        var theirs = other.port == -1 ? other.getDefaultPort() : other.port;
        return mine == theirs && string.Equals(host, other.host, StringComparison.OrdinalIgnoreCase);
    }

    public string toExternalForm() => protocol + ":" + (authority == null ? "" : "//" + authority) + getFile() + (fragment == null ? "" : "#" + fragment);
    public override string ToString() => toExternalForm();
}

public partial class Blob
{
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);

    // Renders the text content of the markup as a single-column PDF.
    public static Blob toPdf(string html)
    {
        if (html == null) throw new NullPointerException("Argument cannot be null.");
        var text = Regex.Replace(html, @"<(script|style|head)\b.*?</\1\s*>", "", RegexOptions.IgnoreCase | RegexOptions.Singleline);
        text = Regex.Replace(text, @"\s+", " ");
        text = Regex.Replace(text, @"<br\s*/?>|</(p|div|h[1-6]|li|tr|table)\s*>", "\n", RegexOptions.IgnoreCase);
        text = Regex.Replace(text, @"</t[dh]\s*>", " ", RegexOptions.IgnoreCase);
        text = WebUtility.HtmlDecode(Regex.Replace(text, "<[^>]*>", ""));
        var lines = new global::System.Collections.Generic.List<string>();
        foreach (var raw in text.Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length == 0) continue;
            while (line.Length > 90)
            {
                var cut = line.LastIndexOf(' ', 90);
                if (cut <= 0) cut = 90;
                lines.Add(line.Substring(0, cut));
                line = line.Substring(cut).TrimStart();
            }

            lines.Add(line);
        }

        const int perPage = 50;
        var pages = global::System.Math.Max(1, (lines.Count + perPage - 1) / perPage);
        var objects = new global::System.Collections.Generic.List<string>
        {
            "<< /Type /Catalog /Pages 2 0 R >>",
            $"<< /Type /Pages /Count {pages} /Kids [{string.Join(" ", Enumerable.Range(0, pages).Select(p => $"{4 + p * 2} 0 R"))}] >>",
            "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>"
        };
        for (var p = 0; p < pages; p++)
        {
            var body = new StringBuilder("BT /F1 11 Tf 14 TL 50 740 Td\n");
            foreach (var line in lines.Skip(p * perPage).Take(perPage))
                body.Append('(').Append(line.Replace("\\", "\\\\").Replace("(", "\\(").Replace(")", "\\)")).Append(") Tj T*\n");
            body.Append("ET");
            objects.Add($"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Resources << /Font << /F1 3 0 R >> >> /Contents {5 + p * 2} 0 R >>");
            objects.Add($"<< /Length {body.Length} >>\nstream\n{body}\nendstream");
        }

        var pdf = new StringBuilder("%PDF-1.4\n");
        var offsets = new global::System.Collections.Generic.List<int>();
        for (var i = 0; i < objects.Count; i++)
        {
            offsets.Add(pdf.Length);
            pdf.Append($"{i + 1} 0 obj\n{objects[i]}\nendobj\n");
        }

        var xref = pdf.Length;
        pdf.Append($"xref\n0 {objects.Count + 1}\n0000000000 65535 f \n");
        foreach (var o in offsets) pdf.Append(o.ToString("D10")).Append(" 00000 n \n");
        pdf.Append($"trailer\n<< /Size {objects.Count + 1} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n");
        return new Blob(Encoding.Latin1.GetBytes(pdf.ToString()));
    }
}

internal static class MessageFormat
{
    public static string RightPad(string value, int length, string pad)
    {
        if (length <= value.Length) return value;
        if (string.IsNullOrEmpty(pad)) pad = " ";
        var sb = new StringBuilder(value, length);
        for (var i = 0; sb.Length < length; i++) sb.Append(pad[i % pad.Length]);
        return sb.ToString();
    }

    // '' is a quote. A paired quote hides placeholders. An unpaired quote stays literal.
    public static string Format<T>(string pattern, List<T> args)
    {
        if (args == null || pattern == null) return pattern;
        var sb = new StringBuilder(pattern.Length);
        var quoted = false;
        for (var i = 0; i < pattern.Length; i++)
        {
            var c = pattern[i];
            if (c == '\'')
            {
                if (i + 1 < pattern.Length && pattern[i + 1] == '\'') { sb.Append('\''); i++; }
                else if (quoted) quoted = false;
                else if (HasClosingQuote(pattern, i + 1)) quoted = true;
                else sb.Append('\'');
                continue;
            }

            if (c == '{' && !quoted)
            {
                var end = pattern.IndexOf('}', i + 1);
                if (end < 0 && pattern.IndexOf('\'', 0, i) < 0) throw new StringException("Unmatched '{' braces in message \"" + pattern + "\"");
                if (end > i)
                {
                    var spec = pattern.Substring(i + 1, end - i - 1).Trim();
                    if (int.TryParse(spec, NumberStyles.None, CultureInfo.InvariantCulture, out var index))
                    {
                        if (index < args.Count) sb.Append(Text(args[index]));
                        else sb.Append('{').Append(index).Append('}');
                        i = end;
                        continue;
                    }

                    if (Regex.IsMatch(spec, @"^[A-Za-z_]\w*$"))
                        throw new StringException("This method is not available in MessageFormat objects that use alphanumeric argument names.");
                }
            }

            sb.Append(c);
        }

        return sb.ToString();
    }

    private static bool HasClosingQuote(string pattern, int from)
    {
        for (var i = from; i < pattern.Length; i++)
        {
            if (pattern[i] != '\'') continue;
            if (i + 1 < pattern.Length && pattern[i + 1] == '\'') { i++; continue; }
            return true;
        }

        return false;
    }

    // MessageFormat renders numbers without trailing fractional zeros.
    private static string Text(object value) => ApexBoxing.Unbox(value) switch
    {
        null => "null",
        Date day => day.format() + " 00:00:00",
        decimal d => Wide15ADecimal.TextOf(value) ?? d.ToString("0.############################", CultureInfo.InvariantCulture),
        bool b => b ? "true" : "false",
        SObject record => ApexText.Format(record),
        System.AccessLevel level => Wide11ACompat.LevelText(level),
        _ => Convert.ToString(value, CultureInfo.InvariantCulture)
    };
}

// Apex orders strings case-insensitively and puts null first.
public static class ApexStringOrder
{
    private static int Compare(object left, object right)
    {
        var a = left?.ToString();
        var b = right?.ToString();
        if (a == null || b == null) return a == null ? (b == null ? 0 : -1) : 1;
        return string.CompareOrdinal(a.ToLowerInvariant(), b.ToLowerInvariant());
    }

    public static bool Lt(object a, object b) => Compare(a, b) < 0;
    public static bool Le(object a, object b) => Compare(a, b) <= 0;
    public static bool Gt(object a, object b) => Compare(a, b) > 0;
    public static bool Ge(object a, object b) => Compare(a, b) >= 0;
}
