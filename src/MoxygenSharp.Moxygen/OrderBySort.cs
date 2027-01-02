using System;
using System.Linq;
using Apex.ApexSharp.Extensions;
using Apex.System;

namespace MoxygenSharp.Moxygen;

// Mirrors SObjectComparator for one ORDER BY sort, reading each row's values once.
// The same comparisons run through the same sort, so ties keep their order.
public static class OrderBySort
{
    private sealed class Row
    {
        public SObject Record;
        public object[] Keys;
        public int Read;
    }

    public static void Run(List<SObject> rows, global::Moxygen.SObjectComparator comparator)
    {
        if (ClassStubs.Any && ClassStubs.IsStub(comparator) || rows.Count < 2 || rows.Any(r => r == null)) { rows.sort(comparator); return; }
        var columns = comparator.fields.keySet().Select(f => comparator.fields.get(f)).ToArray();
        var descending = columns.Select(c => ApexEquals.Eq(c.get("order"), "desc")).ToArray();
        var nullFirst = columns.Select(c => ApexEquals.Eq(c.get("nullDir"), "first") ? 1 : -1).ToArray();
        var ranks = columns.Select(c => c.get("relationshipName") is string rel && rel.Contains('.') ? null : Wide10BSort.Ranks(rows[0].ApiName, c.get("fieldApiName"))).ToArray();
        var objects = new global::Moxygen.ObjectComparator();
        var items = rows.Select(r => new Row { Record = r, Keys = new object[columns.Length] }).ToList();

        object Key(Row row, int i)
        {
            if (row.Read <= i) { row.Keys[i] = comparator.getFieldValue(row.Record, columns[i]); row.Read = i + 1; }
            return row.Keys[i];
        }

        int Compare(Row a, Row b)
        {
            for (var i = 0; i < columns.Length; i++)
            {
                var x = Key(a, i);
                var y = Key(b, i);
                int result;
                if (x is Datetime dx && y is Datetime dy)
                {
                    if (dx.Equals(dy)) continue;
                    result = dx.getTime().CompareTo(dy.getTime());
                }
                else if (x is Date ex && y is Date ey) result = ex.CompareTo(ey);
                else if (x is string sx && y is string sy) result = ranks[i] != null ? Wide10BSort.Compare(ranks[i], sx, sy) : string.Compare(sx, sy, global::System.StringComparison.OrdinalIgnoreCase);
                else
                {
                    if (ApexEquals.Eq(x, y)) continue;
                    if (x == null) return -nullFirst[i];
                    if (y == null) return nullFirst[i];
                    if (!MixedSortKeys.TryCompare(x, y, out result)) result = objects.compare(x, y);
                }
                if (result != 0) return descending[i] ? result * -1 : result;
            }
            return 0;
        }

        try { items.Sort(Compare); }
        catch (global::System.Exception) { rows.sort(comparator); return; }
        for (var i = 0; i < items.Count; i++) rows[i] = items[i].Record;
    }
}
