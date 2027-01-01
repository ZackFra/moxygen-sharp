namespace Apex.System;

public partial class SObject
{
    // Content-based hash for explicit hashCode() calls. Collections keep a
    // type-only hash so records mutated while stored stay findable.
    internal int ContentHash(int depth = 0)
    {
        unchecked
        {
            var hash = StringComparer.OrdinalIgnoreCase.GetHashCode(ApiName ?? "");
            if (depth > 8) return hash;
            foreach (var pair in fields)
            {
                var value = ApexBoxing.Unbox(pair.Value);
                if (value == null) continue;
                hash += StringComparer.OrdinalIgnoreCase.GetHashCode(pair.Key) * 31 + ValueHash(value, depth);
            }
            foreach (var pair in parents)
                if (pair.Value != null) hash += StringComparer.OrdinalIgnoreCase.GetHashCode(pair.Key) * 17 + pair.Value.ContentHash(depth + 1);
            foreach (var pair in children)
            {
                if (pair.Value == null) continue;
                for (var i = 0; i < pair.Value.Count; i++) hash += (i + 7) * (pair.Value[i]?.ContentHash(depth + 1) ?? 0);
            }
            return hash;
        }
    }

    private static int ValueHash(object value, int depth) => value switch
    {
        int or long or decimal or double or float or short => Convert.ToDouble(value).GetHashCode(),
        ID id => id.ToString().Substring(0, global::System.Math.Min(15, id.ToString().Length)).GetHashCode(),
        string s when s.Length == 18 => s.Substring(0, 15).GetHashCode(),
        SObject r => r.ContentHash(depth + 1),
        Blob b => b.bytes().Length,
        _ => value.GetHashCode(),
    };
}
