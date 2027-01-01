using DT = System.DateTime;

namespace Apex.System;

// Next fire time of a Quartz cron expression; null when the form is not supported.
internal static class CronNextFire
{
    private static readonly string[] Months = "JAN FEB MAR APR MAY JUN JUL AUG SEP OCT NOV DEC".Split(' ');
    private static readonly string[] Days = "SUN MON TUE WED THU FRI SAT".Split(' ');

    public static Datetime After(string expression, Datetime after)
    {
        var f = expression?.ToUpperInvariant().Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
        if (f == null || f.Length is < 6 or > 7) return null;
        try
        {
            var seconds = Values(f[0], 0, 59);
            var minutes = Values(f[1], 0, 59);
            var hours = Values(f[2], 0, 23);
            var days = Values(f[3], 1, 31);
            var months = Values(f[4], 1, 12, Months);
            var weekdays = Values(f[5], 1, 7, Days);
            var start = after.toDateTime().AddSeconds(1);
            var years = f.Length == 7 ? Values(f[6], 1970, 2299) : Enumerable.Range(start.Year, 8).ToArray();
            foreach (var year in years.Where(y => y >= start.Year))
            foreach (var month in months)
            {
                if (year == start.Year && month < start.Month) continue;
                foreach (var day in days)
                {
                    if (day > DT.DaysInMonth(year, month)) break;
                    var date = new DT(year, month, day, 0, 0, 0, DateTimeKind.Utc);
                    if (date < start.Date || !weekdays.Contains((int)date.DayOfWeek + 1)) continue;
                    foreach (var h in hours)
                    foreach (var m in minutes)
                    foreach (var s in seconds)
                    {
                        var at = date.AddHours(h).AddMinutes(m).AddSeconds(s);
                        if (at >= start) return new Datetime(at);
                    }
                }
            }
        }
        catch (global::System.Exception e) when (e is FormatException or OverflowException or IndexOutOfRangeException) { }
        return null;
    }

    private static int Number(string text, int min, int max, string[] names)
    {
        var named = names == null ? -1 : Array.IndexOf(names, text);
        var value = named >= 0 ? named + 1 : int.Parse(text, global::System.Globalization.NumberStyles.None);
        if (value < min || value > max) throw new FormatException(text);
        return value;
    }

    private static int[] Values(string field, int min, int max, string[] names = null)
    {
        var result = new SortedSet<int>();
        foreach (var part in field.Split(','))
        {
            var slash = part.Split('/');
            var step = slash.Length > 1 ? Number(slash[1], 1, max, null) : 1;
            int from, to;
            if (slash[0] is "*" or "?") (from, to) = (min, max);
            else
            {
                var range = slash[0].Split('-');
                from = Number(range[0], min, max, names);
                to = range.Length > 1 ? Number(range[1], min, max, names) : slash.Length > 1 ? max : from;
                if (to < from) throw new FormatException(part);
            }
            for (var v = from; v <= to; v += step) result.Add(v);
        }
        return result.ToArray();
    }
}

// Salesforce wording for JSON input that ends early.
internal static class JsonEndOfInput
{
    public static string Describe(string json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        var open = new Stack<char>();
        var inString = false;
        for (var i = 0; i < json.Length; i++)
        {
            var c = json[i];
            if (inString)
            {
                if (c == '\\') i++;
                else if (c == '"') inString = false;
            }
            else if (c == '"') inString = true;
            else if (c is '{' or '[') open.Push(c);
            else if (c is '}' or ']')
            {
                if (open.Count == 0 || open.Pop() != (c == '}' ? '{' : '[')) return null;
            }
        }

        var line = json.Count(c => c == '\n') + 1;
        var column = json.Length - json.LastIndexOf('\n');
        var at = $"[line:{line}, column:{column}]";
        if (inString) return "Unexpected end-of-input: was expecting closing quote for a string value at " + at;
        if (open.Count == 0) return null;
        var kind = open.Peek() == '{' ? "OBJECT" : "ARRAY";
        return json.TrimEnd()[^1] is '{' or '['
            ? $"Unexpected end-of-input: expected close marker for {kind} (from {at})"
            : $"Unexpected end-of-input within/between {kind} entries at {at}";
    }
}
