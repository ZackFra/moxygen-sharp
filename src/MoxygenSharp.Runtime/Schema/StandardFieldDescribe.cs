namespace Apex.System;

// Labels and sizes of fields on the common standard objects, as a default org reports them.
internal static class StandardFieldDescribe
{
    internal sealed record Entry(string Label, int Length, int Scale, int Digits, string Type);

    private static readonly Lazy<Dictionary<string, Entry>> Data = new(() =>
    {
        var map = new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);
        using var stream = typeof(StandardFieldDescribe).Assembly.GetManifestResourceStream("StandardDescribe.tsv");
        if (stream == null) return map;
        using var reader = new global::System.IO.StreamReader(stream);
        while (reader.ReadLine() is { } line)
        {
            var c = line.Split('\t');
            if (c.Length == 7) map[c[0] + "." + c[1]] = new Entry(c[2], int.Parse(c[3]), int.Parse(c[4]), int.Parse(c[5]), c[6]);
        }
        return map;
    });

    private static readonly global::System.Collections.Concurrent.ConcurrentDictionary<string, string> Derived = new();

    internal static Entry Find(string o, string f) =>
        o == null || f == null || o.Contains("__") || f.Contains("__") ? null : Data.Value.GetValueOrDefault(o + "." + f) ?? SchemaCatalog.GatedEntry(o, f);

    internal static string Label(string o, string f)
    {
        if (o == null || f == null || o.Contains("__") || f.Contains("__")) return f;
        if ((Find(o, f) ?? Find(Wide7CCompat.DescribeTwin(o, f), f)) is { } e) return e.Label;
        if (Wide22BDescribe.Field(o, f)?.Label is { } seen) return seen;
        return Derived.GetOrAdd(f, n =>
        {
            var words = global::System.Text.RegularExpressions.Regex.Replace(n, "(?<=[a-z0-9])(?=[A-Z])", " ");
            return words.EndsWith(" Id", StringComparison.Ordinal) ? words[..^2] + "ID" : words;
        });
    }
}
