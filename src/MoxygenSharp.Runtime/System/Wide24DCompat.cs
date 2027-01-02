using System.Buffers.Binary;
using System.Numerics;
using System.Security.Cryptography;
using System.Text;

namespace Apex.System;

public partial class OrgLimit
{
    public override string ToString() => $"OrgLimit[{name}: consumed {getValue()} of {limit}]";
}

public partial class Request
{
    public override string ToString() => $"RequestImpl:[Request.instance=(already output), quiddity={getQuiddity()}, requestId={id}]";
}

public static partial class Crypto
{
    public static Blob generateAesKey(int? size) => generateAesKey(size ?? throw new NullPointerException("Argument cannot be null."));
}

// SHA-224, which .NET does not provide.
internal static class Wide24DSha224
{
    private static readonly uint[] K =
    {
        0x428a2f98, 0x71374491, 0xb5c0fbcf, 0xe9b5dba5, 0x3956c25b, 0x59f111f1, 0x923f82a4, 0xab1c5ed5,
        0xd807aa98, 0x12835b01, 0x243185be, 0x550c7dc3, 0x72be5d74, 0x80deb1fe, 0x9bdc06a7, 0xc19bf174,
        0xe49b69c1, 0xefbe4786, 0x0fc19dc6, 0x240ca1cc, 0x2de92c6f, 0x4a7484aa, 0x5cb0a9dc, 0x76f988da,
        0x983e5152, 0xa831c66d, 0xb00327c8, 0xbf597fc7, 0xc6e00bf3, 0xd5a79147, 0x06ca6351, 0x14292967,
        0x27b70a85, 0x2e1b2138, 0x4d2c6dfc, 0x53380d13, 0x650a7354, 0x766a0abb, 0x81c2c92e, 0x92722c85,
        0xa2bfe8a1, 0xa81a664b, 0xc24b8b70, 0xc76c51a3, 0xd192e819, 0xd6990624, 0xf40e3585, 0x106aa070,
        0x19a4c116, 0x1e376c08, 0x2748774c, 0x34b0bcb5, 0x391c0cb3, 0x4ed8aa4a, 0x5b9cca4f, 0x682e6ff3,
        0x748f82ee, 0x78a5636f, 0x84c87814, 0x8cc70208, 0x90befffa, 0xa4506ceb, 0xbef9a3f7, 0xc67178f2,
    };

    internal static byte[] Hash(byte[] data)
    {
        uint[] h = { 0xc1059ed8, 0x367cd507, 0x3070dd17, 0xf70e5939, 0xffc00b31, 0x68581511, 0x64f98fa7, 0xbefa4fa4 };
        var padded = new byte[(data.Length + 8) / 64 * 64 + 64];
        data.CopyTo(padded, 0);
        padded[data.Length] = 0x80;
        BinaryPrimitives.WriteUInt64BigEndian(padded.AsSpan(padded.Length - 8), (ulong)data.Length * 8);
        var w = new uint[64];
        static uint R(uint x, int n) => BitOperations.RotateRight(x, n);
        unchecked
        {
            for (var at = 0; at < padded.Length; at += 64)
            {
                for (var i = 0; i < 16; i++) w[i] = BinaryPrimitives.ReadUInt32BigEndian(padded.AsSpan(at + i * 4));
                for (var i = 16; i < 64; i++)
                    w[i] = w[i - 16] + (R(w[i - 15], 7) ^ R(w[i - 15], 18) ^ (w[i - 15] >> 3)) + w[i - 7] + (R(w[i - 2], 17) ^ R(w[i - 2], 19) ^ (w[i - 2] >> 10));
                uint a = h[0], b = h[1], c = h[2], d = h[3], e = h[4], f = h[5], g = h[6], hh = h[7];
                for (var i = 0; i < 64; i++)
                {
                    var t1 = hh + (R(e, 6) ^ R(e, 11) ^ R(e, 25)) + ((e & f) ^ (~e & g)) + K[i] + w[i];
                    var t2 = (R(a, 2) ^ R(a, 13) ^ R(a, 22)) + ((a & b) ^ (a & c) ^ (b & c));
                    (hh, g, f, e, d, c, b, a) = (g, f, e, d + t1, c, b, a, t1 + t2);
                }
                h[0] += a; h[1] += b; h[2] += c; h[3] += d; h[4] += e; h[5] += f; h[6] += g; h[7] += hh;
            }
        }
        var result = new byte[28];
        for (var i = 0; i < 7; i++) BinaryPrimitives.WriteUInt32BigEndian(result.AsSpan(i * 4), h[i]);
        return result;
    }

    internal static byte[] Mac(byte[] key, byte[] data)
    {
        var block = new byte[64];
        (key.Length > 64 ? Hash(key) : key).CopyTo(block, 0);
        var inner = Hash(block.Select(x => (byte)(x ^ 0x36)).Concat(data).ToArray());
        return Hash(block.Select(x => (byte)(x ^ 0x5c)).Concat(inner).ToArray());
    }
}

internal static partial class UrlCodec
{
    internal static bool Wide24DMarked(string encoding) => encoding.Equals("utf-16", StringComparison.OrdinalIgnoreCase) || encoding.Equals("utf16", StringComparison.OrdinalIgnoreCase);

    private static bool Wide24DSafe(char c) => char.IsAsciiLetterOrDigit(c) || c is ' ' or '.' or '-' or '*' or '_';

    // Java encodes each run of unsafe characters separately, so multi-byte charsets keep safe characters intact.
    internal static string Wide24DEncode(string input, Encoding charset, bool marked)
    {
        var sb = new StringBuilder();
        for (var i = 0; i < input.Length;)
        {
            var c = input[i];
            if (c == ' ') { sb.Append('+'); i++; continue; }
            if (Wide24DSafe(c)) { sb.Append(c); i++; continue; }
            var end = i;
            while (end < input.Length && !Wide24DSafe(input[end])) end++;
            var run = input[i..end];
            var bytes = charset.GetBytes(run);
            if (marked) bytes = new byte[] { 0xFE, 0xFF }.Concat(bytes).ToArray();
            foreach (var b in bytes)
                sb.Append('%').Append(b.ToString("X2"));
            i = end;
        }
        return sb.ToString();
    }

    internal static string Wide24DDecode(Encoding charset, byte[] bytes, bool marked)
    {
        if (!marked || bytes.Length < 2) return charset.GetString(bytes);
        if (bytes[0] == 0xFE && bytes[1] == 0xFF) return charset.GetString(bytes, 2, bytes.Length - 2);
        if (bytes[0] == 0xFF && bytes[1] == 0xFE) return Encoding.Unicode.GetString(bytes, 2, bytes.Length - 2);
        return charset.GetString(bytes);
    }
}

public static partial class Compression
{
    public partial class ZipWriter
    {
        private readonly Dictionary<string, ZipEntry> wide24DAdded = new(StringComparer.Ordinal);

        public Set<string> getEntryNames() => new(entries.Select(e => e.Name).OrderBy(n => n, StringComparer.Ordinal));
        public ZipEntry getEntry(string entryName) => entryName != null && entries.Any(e => e.Name == entryName) ? wide24DAdded[entryName] : null;
        public ZipEntry addEntry(ZipEntry entry) => addEntry(entry.getName(), entry.getContent());
    }
}

internal static partial class BusinessHoursRuntime
{
    private static void Wide24DCheck(ID id, Datetime at, string what)
    {
        if (id == null) throw new NullPointerException("Business Hours Id cannot be null");
        if (at == null) throw new NullPointerException(what + " date cannot be null");
    }

    internal static Datetime Wide24DAdd(ID id, Datetime at, long? interval)
    {
        Wide24DCheck(id, at, "Start");
        return Add(id, at, interval ?? throw new NullPointerException("Interval cannot be null"));
    }

    internal const string Wide24DMissing = "BusinessHours record not found.This may indicate: 1) Invalid BusinessHours ID, 2) Data corruption, or 3) Missing setup.";

    internal static Datetime Wide24DAddGmt(ID id, Datetime at, long? interval)
    {
        Load(id);
        if (at == null) throw new MathException("Cannot invoke \"java.util.Calendar.clone()\" because \"startDateCal\" is null");
        return Wide24DAdd(id, at, interval);
    }

    private static bool Wide24DAlwaysOpen(SObject hours) => Enumerable.Range(0, 7).All(d => Window(hours, d).AllDay);
}

// Apex parses Url strings the way java.net.URI does.
public partial class Url
{
    private bool wide24DOpaque, wide24DRegistry;

    private static readonly global::System.Text.RegularExpressions.Regex Wide24DHost = new(@"^(\[[0-9A-Fa-f:.%]+\]|[A-Za-z0-9]([A-Za-z0-9-]*[A-Za-z0-9])?(\.[A-Za-z0-9]([A-Za-z0-9-]*[A-Za-z0-9])?)*\.?)$");

    public static string getFileFieldURL(string entityId, string fieldName)
    {
        if (fieldName == null || !fieldName.EndsWith("__c", StringComparison.OrdinalIgnoreCase) && fieldName != "Body")
            throw new HandledException($"Invalid parameter value \"{fieldName ?? "null"}\" for parameter \"fieldName\".");
        return getOrgDomainUrl().toExternalForm() + "/servlet/fileField?entityId=" + entityId + "&field=" + fieldName;
    }

    private static void Wide24DCheck(string spec)
    {
        var stop = spec.IndexOfAny(new[] { '/', '?', '#', ':' });
        var colon = stop >= 0 && spec[stop] == ':' ? stop : -1;
        var hash = spec.IndexOf('#');
        var mark = spec.IndexOf('?');
        if (hash >= 0 && mark > hash) mark = -1;
        var authorityEnd = -1;
        var start = colon + 1;
        if (string.CompareOrdinal(spec, start, "//", 0, 2) == 0)
        {
            authorityEnd = spec.IndexOfAny(new[] { '/', '?', '#' }, start + 2);
            if (authorityEnd < 0) authorityEnd = spec.Length;
        }
        for (var i = 0; i < spec.Length; i++)
        {
            var c = spec[i];
            if (c == '%' && (i + 2 >= spec.Length || !Uri.IsHexDigit(spec[i + 1]) || !Uri.IsHexDigit(spec[i + 2])))
                throw new StringException($"Malformed escape pair at index {i}: {spec}");
            if (!(char.IsWhiteSpace(c) || char.IsControl(c) || "\"<>\\^`{|}".IndexOf(c) >= 0 || c == '#' && i > hash)) continue;
            var part = i < colon ? "scheme name" : hash >= 0 && i > hash ? "fragment" : i < authorityEnd ? "authority"
                : colon >= 0 && start < spec.Length && spec[start] != '/' ? "opaque part" : mark >= 0 && i > mark ? "query" : "path";
            throw new StringException($"Illegal character in {part} at index {i}: {spec}");
        }
    }

    private void Wide24DParse(string rest)
    {
        if (rest.Length > 0 && rest[0] != '/')
        {
            wide24DOpaque = true;
            var hash = rest.IndexOf('#');
            if (hash >= 0) { fragment = rest.Substring(hash + 1); rest = rest.Substring(0, hash); }
            path = rest;
            return;
        }
        if (!rest.StartsWith("//", StringComparison.Ordinal)) { ParseFile(rest); return; }
        var end = rest.IndexOfAny(new[] { '/', '?', '#' }, 2);
        if (end < 0) end = rest.Length;
        authority = rest.Substring(2, end - 2);
        ParseFile(rest.Substring(end));
        Wide24DAuthority();
    }

    private void Wide24DAuthority()
    {
        var at = authority.LastIndexOf('@');
        var name = authority.Substring(at + 1);
        var colon = name.LastIndexOf(':');
        var number = -1;
        var valid = true;
        if (colon > name.LastIndexOf(']'))
        {
            var digits = name.Substring(colon + 1);
            name = name.Substring(0, colon);
            if (digits.Length > 0 && !int.TryParse(digits, global::System.Globalization.NumberStyles.None, global::System.Globalization.CultureInfo.InvariantCulture, out number))
            {
                valid = false;
                wide24DRegistry = true;
            }
        }
        if (valid && name.Length > 0 && !Wide24DHost.IsMatch(name)) valid = false;
        if (!valid) { host = ""; port = -1; userInfo = null; return; }
        host = name;
        port = number;
        if (at >= 0) userInfo = authority.Substring(0, at);
    }

    private void Wide24DResolve(Url context, string spec)
    {
        protocol = context.protocol;
        if (context.wide24DOpaque && !spec.StartsWith('#'))
        {
            protocol = null;
            wide24DOpaque = true;
            ParseFile(spec);
            return;
        }
        authority = context.authority; userInfo = context.userInfo; host = context.host; port = context.port;
        wide24DOpaque = context.wide24DOpaque; wide24DRegistry = context.wide24DRegistry;
        ParseFile(spec);
        if (spec.StartsWith('#')) { path = context.path; query = context.query; return; }
        if (path.StartsWith('/')) { path = Normalize(path); return; }
        var cut = context.path.LastIndexOf('/');
        var joined = (cut < 0 ? "" : context.path.Substring(0, cut + 1)) + path;
        if (joined.Length == 0) return;
        path = Normalize(joined.StartsWith('/') ? joined : "/" + joined);
    }

    private void Wide24DBuild(string scheme, string name, int number, string file)
    {
        protocol = (scheme ?? throw new NullPointerException("Argument cannot be null.")).ToLowerInvariant();
        if (number < -1) throw new StringException("Invalid port number :" + number);
        if (protocol is not ("http" or "https" or "ftp" or "file" or "mailto" or "jar" or "jrt")) throw new StringException("unknown protocol: " + scheme);
        host = name ?? "";
        port = number;
        if (name != null || number != -1) authority = number == -1 ? host : host + ":" + number;
        ParseFile(file ?? "");
        if (authority != null && path.Length > 0 && path[0] != '/')
        {
            authority += path;
            path = "";
            Wide24DAuthority();
        }
    }
}

public partial class PageReference
{
    public PageReference setRedirect(ApexBoolean redirect) => setRedirect((bool?)redirect ?? throw new NullPointerException("Argument 1 cannot be null"));
}
