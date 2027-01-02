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
    // An Id put into a text field stays an Id for get() and reads as text through the property.
    protected string TextField(string fieldName)
    {
        var value = get(fieldName);
        return value is ID id ? id.ToString() : value as string;
    }

    // Direct access to an unset checkbox on a new record reads false; get() still returns null.
    protected bool? Checkbox(string fieldName) =>
        fields.TryGetValue(fieldName, out var value) ? value as bool? ?? (value == null ? false : null) : false;
}
