namespace Apex.System;

internal static class HeaderOrder
{
    // HTTP header keys come back in the bucket order of a java.util.HashMap.
    public static List<string> Keys(IEnumerable<string> keys)
    {
        var all = keys.ToList();
        var capacity = 16;
        while (all.Count > capacity * 3 / 4) capacity *= 2;
        int Bucket(string key)
        {
            var h = 0;
            foreach (var c in key ?? "") h = unchecked(31 * h + c);
            return (h ^ (h >>> 16)) & (capacity - 1);
        }
        return new List<string>(all.OrderBy(Bucket));
    }
}

public partial class SObject
{
    // Direct access to an unset checkbox on a new record reads false; get() still returns null.
    protected bool? Checkbox(string fieldName) =>
        fields.TryGetValue(fieldName, out var value) ? value as bool? : Id == null ? false : null;
}
