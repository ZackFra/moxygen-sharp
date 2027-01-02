using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;

namespace Apex.System;

// Maps lines of generated C# back to the Apex statements they came from.
internal static class Wide14BLines
{
    private const string Marker = "// moxygen-apex:";
    private static readonly ConcurrentDictionary<string, int[]> Maps = new();
    private static readonly Regex Token = new(@"[A-Za-z_]\w*|\d+", RegexOptions.Compiled);
    private static readonly Regex TriggerHead = new(@"\btrigger\s+\w+\s+on\s+\w+\s*\([^)]*\)\s*\{", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly HashSet<string> Noise = new(("public private protected global static final override virtual abstract with without sharing inherited new var void int integer string bool boolean long double decimal object null true false this default apex system global apexstdlib apextext apexinstanceof wide6ecompat bounded valueof text eq neq format tostring moxygenstubbableattribute transient testmethod istest test item").Split(' '));

    private sealed class Segment
    {
        public int Line, End;
        public HashSet<string> Words = new();
    }

    internal static int Line(StackFrame frame)
    {
        var line = frame.GetFileLineNumber();
        if (line <= 0) return 0;
        var path = frame.GetFileName();
        if (path == null) return 0;
        var map = Maps.GetOrAdd(path, Load);
        return map != null && line < map.Length ? map[line] : 0;
    }

    private static int[] Load(string path)
    {
        try
        {
            var generated = File.Exists(path + ".final") ? path + ".final" : path;
            if (!File.Exists(generated)) return null;
            var code = File.ReadAllText(generated);
            var at = code.LastIndexOf(Marker, StringComparison.Ordinal);
            if (at < 0) return null;
            using var zip = new GZipStream(new MemoryStream(Convert.FromBase64String(code.Substring(at + Marker.Length).Trim())), CompressionMode.Decompress);
            using var reader = new StreamReader(zip, Encoding.UTF8);
            var apex = reader.ReadToEnd();
            return Align(code.Substring(0, at), apex.Substring(1), apex[0] == 'T');
        }
        catch (global::System.Exception e) when (e is IOException or UnauthorizedAccessException or FormatException or InvalidDataException or ArgumentException) { return null; }
    }

    // Blanks comments and collects literal text separately.
    private static string Mask(string text, bool csharp, List<(int At, string Text)> literals)
    {
        var chars = text.ToCharArray();
        void Blank(int a, int b) { for (var k = a; k < b && k < chars.Length; k++) if (chars[k] != '\n') chars[k] = ' '; }
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (c == '/' && i + 1 < text.Length && text[i + 1] == '/')
            {
                var end = text.IndexOf('\n', i);
                if (end < 0) end = text.Length;
                Blank(i, end); i = end;
            }
            else if (c == '/' && i + 1 < text.Length && text[i + 1] == '*')
            {
                var end = text.IndexOf("*/", i + 2, StringComparison.Ordinal);
                end = end < 0 ? text.Length : end + 2;
                Blank(i, end); i = end - 1;
            }
            else if (c == '\'' || csharp && c == '"')
            {
                var verbatim = csharp && c == '"' && i > 0 && text[i - 1] == '@';
                var j = i + 1;
                while (j < text.Length && text[j] != c)
                {
                    if (!verbatim && text[j] == '\\') j++;
                    else if (!verbatim && text[j] == '\n') break;
                    j++;
                }
                j = global::System.Math.Min(j, text.Length);
                literals.Add((i, text.Substring(i + 1, global::System.Math.Max(0, j - i - 1))));
                Blank(i, j + 1);
                chars[i] = '"';
                i = j;
            }
        }
        return new string(chars);
    }

    private static List<Segment> Split(string text, bool csharp, int from)
    {
        var literals = new List<(int At, string Text)>();
        var masked = Mask(text, csharp, literals);
        var list = new List<Segment>();
        var line = 1;
        var start = -1;
        var depth = 0;
        var lit = 0;
        var startLine = 1;
        void Close(int end)
        {
            if (start < 0) return;
            var s = new Segment { Line = startLine, End = line };
            foreach (Match m in Token.Matches(masked, start))
            {
                if (m.Index >= end) break;
                var w = m.Value.ToLowerInvariant();
                if (!Noise.Contains(w)) s.Words.Add(w);
            }
            while (lit < literals.Count && literals[lit].At < end)
            {
                if (literals[lit].At >= start && literals[lit].Text.Length > 0) s.Words.Add("'" + literals[lit].Text.ToLowerInvariant());
                lit++;
            }
            list.Add(s);
            start = -1;
        }
        for (var i = 0; i < masked.Length; i++)
        {
            var c = masked[i];
            if (c == '\n') { line++; continue; }
            if (i < from || char.IsWhiteSpace(c)) continue;
            if (c == '(') depth++;
            else if (c == ')' && depth > 0) depth--;
            if (depth == 0 && c is ';' or '{' or '}') { Close(i); continue; }
            if (start < 0) { start = i; startLine = line; }
        }
        Close(masked.Length);
        return list;
    }

    private static double Score(Segment a, Segment b)
    {
        if (a.Words.Count == 0 || b.Words.Count == 0) return a.Words.Count == b.Words.Count ? 0.3 : 0;
        var shared = 0;
        foreach (var w in a.Words) if (b.Words.Contains(w)) shared++;
        return shared == 0 ? -0.5 : 0.5 + 2.0 * shared / (a.Words.Count + b.Words.Count);
    }

    internal static int[] Align(string code, string apex, bool trigger)
    {
        var from = 0;
        if (trigger)
        {
            var head = TriggerHead.Match(Mask(apex, false, new()));
            if (head.Success) from = head.Index + head.Length;
        }
        var body = code.IndexOf("namespace ", StringComparison.Ordinal);
        var g = Split(code, true, global::System.Math.Max(0, body));
        g.RemoveAll(s => s.Words.Contains("using") || s.Words.Contains("namespace"));
        if (trigger)
        {
            var run = g.FindIndex(s => s.Words.Contains("run"));
            if (run >= 0) g.RemoveRange(0, run + 1);
        }
        var a = Split(apex, false, from);
        int n = g.Count, m = a.Count;
        if (n == 0 || m == 0) return null;

        var band = global::System.Math.Max(40, global::System.Math.Abs(n - m) + 20);
        band = global::System.Math.Min(band, 400);
        var width = 2 * band + 1;
        var best = new float[(long)(n + 1) * width];
        var move = new byte[best.Length];
        const float gap = -0.4f;
        int Lo(int i) => (int)((long)i * m / n) - band;
        float Get(int i, int j)
        {
            var k = j - Lo(i);
            return k < 0 || k >= width || j < 0 ? float.NegativeInfinity : best[i * width + k];
        }
        Array.Fill(best, float.NegativeInfinity);
        best[band] = 0;
        for (var i = 0; i <= n; i++)
        {
            var lo = Lo(i);
            for (var k = 0; k < width; k++)
            {
                var j = lo + k;
                if (j < 0 || j > m || i == 0 && j == 0) continue;
                float v = float.NegativeInfinity; byte d = 0;
                if (i > 0 && j > 0) { v = Get(i - 1, j - 1) + (float)Score(g[i - 1], a[j - 1]); d = 1; }
                if (i > 0 && Get(i - 1, j) + gap is var up && up > v) { v = up; d = 2; }
                if (j > 0 && Get(i, j - 1) + gap is var left && left > v) { v = left; d = 3; }
                best[i * width + k] = v; move[i * width + k] = d;
            }
        }
        var match = new int[n];
        Array.Fill(match, -1);
        for (int i = n, j = m; i > 0 || j > 0;)
        {
            var k = j - Lo(i);
            var d = k < 0 || k >= width ? 0 : move[i * width + k];
            if (d == 1) { match[--i] = --j; }
            else if (d == 2) i--;
            else if (d == 3) j--;
            else break;
        }

        var total = code.Count(c => c == '\n') + 2;
        var map = new int[total];
        var last = a[0].Line;
        var next = 0;
        var upcoming = new int[n + 1];
        upcoming[n] = -1;
        for (var i = n - 1; i >= 0; i--) upcoming[i] = match[i] >= 0 ? match[i] : upcoming[i + 1];
        for (var line = 1; line < total; line++)
        {
            while (next < n && g[next].End < line) { if (match[next] >= 0) last = a[match[next]].Line; next++; }
            if (next < n && g[next].Line <= line)
            {
                var hit = match[next];
                if (hit >= 0)
                {
                    var span = a[hit].End - a[hit].Line;
                    var own = g[next].End - g[next].Line;
                    map[line] = a[hit].Line + (own > 0 && span > 0 ? (line - g[next].Line) * span / own : 0);
                }
                else map[line] = upcoming[next] >= 0 ? a[upcoming[next]].Line : last;
            }
            else map[line] = last;
        }
        return map;
    }
}
