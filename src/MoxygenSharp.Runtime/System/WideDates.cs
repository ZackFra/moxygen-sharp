using DT = System.DateTime;

namespace Apex.System;

// Apex dates reach before year 1 and after year 9999. Such values keep a stand-in
// DateTime plus a shift counted in 400-year Gregorian cycles, which repeat exactly.
internal static class WideDates
{
    internal const int Cycle = 400;
    internal const long CycleDays = 146097;
    internal const long CycleMs = CycleDays * 86400000L;

    internal static int ShiftFor(long year) =>
        year < 1000 ? (int)global::System.Math.Ceiling((1000 - year) / 400.0) : year > 8000 ? -(int)global::System.Math.Ceiling((year - 8000) / 400.0) : 0;

    // The year in its era, as Apex reports it: astronomical year 0 is year 1.
    internal static int Era(int year) => year > 0 ? year : 1 - year;

    internal static string Text(DT value, int shift, string pattern)
    {
        var text = value.ToString(pattern, global::System.Globalization.CultureInfo.InvariantCulture);
        return shift == 0 ? text : Era(value.Year - shift * Cycle).ToString("0000") + text.Substring(4);
    }

    // Returns the stand-in and shift for a real year, month and day with rollover.
    internal static (DT Value, int Shift) Make(long year, long month, long day)
    {
        var months = year * 12 + month - 1;
        var y = (long)global::System.Math.Floor(months / 12.0);
        var m = (int)(months - y * 12) + 1;
        var shift = ShiftFor(y);
        var start = new DT((int)(y + (long)shift * Cycle), m, 1, 0, 0, 0, DateTimeKind.Utc);
        return Add(start, shift, (day - 1) * TimeSpan.TicksPerDay);
    }

    internal static (DT Value, int Shift) Add(DT value, int shift, long ticks)
    {
        if (shift == 0 && value.Ticks + ticks >= 0 && value.Ticks + ticks <= DT.MaxValue.Ticks) return (value.AddTicks(ticks), 0);
        var cycleTicks = CycleDays * TimeSpan.TicksPerDay;
        var whole = ticks / cycleTicks;
        shift -= (int)whole;
        ticks -= whole * cycleTicks;
        var real = value.Year - (long)shift * Cycle;
        var next = ShiftFor(real);
        value = value.AddYears((next - shift) * Cycle).AddTicks(ticks);
        return Settle(value, next);
    }

    internal static (DT Value, int Shift) AddMonths(DT value, int shift, int months)
    {
        if (shift == 0)
        {
            var target = value.Year * 12L + value.Month - 1 + months;
            if (target >= 12 && target < 120000) return (value.AddMonths(months), 0);
        }
        var whole = months / (Cycle * 12);
        var real = value.Year - (long)shift * Cycle;
        var next = ShiftFor(real);
        value = value.AddYears((next - shift) * Cycle).AddMonths(months - whole * Cycle * 12);
        return Settle(value, next - whole);
    }

    private static (DT, int) Settle(DT value, int shift)
    {
        var real = value.Year - (long)shift * Cycle;
        return real is >= 1 and <= 9999 ? (value.AddYears(-shift * Cycle), 0) : (value, shift);
    }
}

public sealed partial class Date
{
    internal readonly int shift;
    internal Date(DT value, int shift) { this.value = value.Date; this.shift = shift; }
    private static Date Of((DT Value, int Shift) v) => new(v.Value, v.Shift);
    internal int RealYear => value.Year - shift * WideDates.Cycle;
    private long Ordinal => value.Ticks / TimeSpan.TicksPerDay - shift * WideDates.CycleDays;

    private static Date Create(int year, int month, int day)
    {
        if (year is >= 1 and <= 9999)
        {
            try { return new(new DT(year, 1, 1).AddMonths(month - 1).AddDays(day - 1)); }
            catch (ArgumentOutOfRangeException) { }
        }
        return Of(WideDates.Make(year, month, day));
    }

    private Date ShiftDays(int days) => shift == 0 && Fits(days) ? new(value.AddDays(days)) : Of(WideDates.Add(value, shift, days * TimeSpan.TicksPerDay));
    private bool Fits(int days) { var t = value.Ticks + days * TimeSpan.TicksPerDay; return t >= 0 && t <= DT.MaxValue.Ticks; }
}

public sealed partial class Datetime
{
    internal readonly int shift;
    internal Datetime(DT value, int shift) : this(value) { this.shift = shift; }
    private static Datetime Of((DT Value, int Shift) v) => new(v.Value, v.Shift);
    private int RealYear(DT v) => v.Year - shift * WideDates.Cycle;
    private long Order => value.Ticks - shift * WideDates.CycleDays * TimeSpan.TicksPerDay;
    private Datetime Shift(long ticks) => Of(WideDates.Add(value, shift, ticks));
    internal Datetime With(DT v) => new(v, shift);
    private static Datetime FromMs(long ms)
    {
        if (ms >= -62135596800000L && ms <= 253402300799999L) return new(DateTimeOffset.FromUnixTimeMilliseconds(ms).UtcDateTime);
        var anchor = new DT(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var whole = ms / WideDates.CycleMs;
        return Of(WideDates.Add(anchor, (int)-whole, (ms - whole * WideDates.CycleMs) * TimeSpan.TicksPerMillisecond));
    }
}
