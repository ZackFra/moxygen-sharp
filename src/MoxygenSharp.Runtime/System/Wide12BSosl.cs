using System.Text.RegularExpressions;
using Apex.System;
using Results = Apex.System.List<Apex.System.List<Apex.System.SObject>>;

namespace Apex.ApexSharp;

public static partial class Sosl
{
    private static readonly Regex Words = new(@"^[A-Za-z_][\w.]*(?:\s+[A-Za-z_]\w*)+$", RegexOptions.Compiled);
    private static readonly Regex ListView = new(@"\s+USING\s+LISTVIEW\s*=.*$", RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.Compiled);

    private static void CheckSpecs(Apex.System.List<string> specs, bool dynamic)
    {
        var parsed = specs.Select(s => Spec.Match(s)).Where(m => m.Success).ToArray();
        foreach (var spec in parsed)
        {
            var body = spec.Groups["body"].Value.Trim();
            if (body.Length == 0) continue;
            var flat = SoqlCompat.Flat(DataCompatRuntime.Mask(body));
            var clauses = SoqlCompat.Clauses(body, flat, 0, out var first);
            if (parsed.Length > 1 && clauses.Any(c => c.Name == "OFFSET")) throw new SearchException("SOSL only supports OFFSET clause for single entity search");
            if (!dynamic) continue;
            if (clauses.Any(c => c.Name == "WITH")) throw new QueryException("unexpected token: '" + Regex.Match(flat, @"(?<![\w.:])WITH\b", RegexOptions.IgnoreCase).Value + "'");
            foreach (var item in SoqlCompat.Split(ListView.Replace(body.Substring(0, first), "")))
            {
                if (!Words.IsMatch(item)) continue;
                var words = item.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
                throw new QueryException(words.Length == 2 ? "only aggregate expressions use field aliasing" : $"expecting a right parentheses, found '{words[2]}'");
            }
        }
    }

    private static int Cap(string body, Map<string, object> binds)
    {
        if (body.IndexOf("limit", StringComparison.OrdinalIgnoreCase) < 0) return int.MaxValue;
        var limit = SoqlCompat.Clauses(body, SoqlCompat.Flat(DataCompatRuntime.Mask(body)), 0, out _).FirstOrDefault(c => c.Name == "LIMIT").Body;
        return SoqlCompat.Count(limit, binds) is { } n and >= 0 ? n : int.MaxValue;
    }

    // The overall LIMIT is dealt out one row at a time across the returned objects.
    private static void Share(Results results, Apex.System.List<int> caps, int total)
    {
        var shares = new int[results.Count];
        var left = total;
        for (var moved = true; moved && left > 0;)
        {
            moved = false;
            for (var i = 0; i < shares.Length && left > 0; i++)
                if (shares[i] < caps[i]) { shares[i]++; left--; moved = true; }
        }
        for (var i = 0; i < shares.Length; i++)
            if (results[i].Count > shares[i]) results[i].RemoveRange(shares[i], results[i].Count - shares[i]);
    }
}
