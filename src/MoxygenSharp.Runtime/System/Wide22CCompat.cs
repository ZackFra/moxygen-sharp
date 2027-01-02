namespace Apex.System;

// Collection equality and Decimal.divide argument checks observed on a Salesforce org.
public static class Wide22CCompat
{
    public static decimal Divisor(ApexDecimal x) => Wide19CCompat.A(x);
    public static int Scale(ApexInteger x) => Wide19CCompat.A(x);
    public static decimal Divisor(ApexDecimal self, ApexDecimal x) { ApexDecimal.V(self); return Wide19CCompat.A(x); }
    public static int Scale(ApexDecimal self, ApexInteger x) { ApexDecimal.V(self); return Wide19CCompat.A(x); }

    // List search with an argument of another numeric type matches only null.
    public static bool Contains<T>(List<T> list, object item) => IndexOf(list, item) >= 0;
    public static int IndexOf<T>(List<T> list, object item)
    {
        if (list == null) throw ApexBoxing.Npe();
        return item == null ? list.indexOf(default) : Wide23CCompat.Find(list, item) ?? -1;
    }

    // The text form of a set or map shows one entry per numeric value.
    internal static global::System.Collections.Generic.List<T> Distinct<T>(global::System.Collections.Generic.List<T> items, Func<T, object> key)
    {
        if (items.Count < 2) return items;
        HashSet<decimal> seen = null;
        global::System.Collections.Generic.List<T> kept = null;
        for (var i = 0; i < items.Count; i++)
        {
            var k = key(items[i]);
            if (k == null) continue;
            if (k is not (decimal or ApexDecimal)) return items;
            if (k is decimal or ApexDecimal)
            {
                seen ??= new HashSet<decimal>();
                if (!seen.Add(k is ApexDecimal d ? d.v : (decimal)k))
                {
                    kept ??= items.GetRange(0, i);
                    continue;
                }
            }
            kept?.Add(items[i]);
        }
        return kept ?? items;
    }

    // Collections compare Decimal elements the way java.math.BigDecimal.equals does: value and scale.
    internal static bool Same(object left, object right)
    {
        if (left is ApexDecimal a && right is ApexDecimal b) return a.v == b.v && a.v.Scale == b.v.Scale && a.Shift == b.Shift;
        if (left is decimal or ApexDecimal && right is decimal or ApexDecimal)
        {
            var x = left is ApexDecimal p ? p.v : (decimal)left;
            var y = right is ApexDecimal q ? q.v : (decimal)right;
            return x == y && x.Scale == y.Scale && Wide15ADecimal.ShiftOf(left) == Wide15ADecimal.ShiftOf(right);
        }
        return ApexValues.Same(left, right);
    }

    internal static IEqualityComparer<T> ComparerFor<T>() =>
        typeof(T) == typeof(ApexDecimal) ? (IEqualityComparer<T>)(object)DecimalComparer.Instance : null;

    private sealed class DecimalComparer : IEqualityComparer<ApexDecimal>
    {
        internal static readonly DecimalComparer Instance = new();
        public bool Equals(ApexDecimal a, ApexDecimal b) =>
            a is null || b is null ? a is null && b is null : a.v == b.v && a.v.Scale == b.v.Scale && a.Shift == b.Shift;
        public int GetHashCode(ApexDecimal a) => a is null ? 0 : a.v.GetHashCode();
    }
}
