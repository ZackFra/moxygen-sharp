namespace Apex.System;

// Fully specified yyyy-MM-dd values parse the same way every time, so remember them.
internal static class ParsedDates
{
    internal static readonly Dictionary<string, global::System.DateTime> Days = new();
    internal static readonly Dictionary<string, global::System.DateTime> Moments = new();

    internal static bool IsIso(string s) =>
        s != null && s.Length is >= 10 and <= 40 && s[4] == '-' && s[7] == '-' &&
        char.IsAsciiDigit(s[0]) && char.IsAsciiDigit(s[1]) && char.IsAsciiDigit(s[2]) && char.IsAsciiDigit(s[3]) &&
        char.IsAsciiDigit(s[5]) && char.IsAsciiDigit(s[6]) && char.IsAsciiDigit(s[8]) && char.IsAsciiDigit(s[9]) &&
        (s.Length == 10 || s[10] is 'T' or ' ') && s.IndexOf('+') < 0 && (s.Length == 10 || s.IndexOf('-', 10) < 0) &&
        global::System.Globalization.CultureInfo.CurrentCulture.DateTimeFormat.Calendar is global::System.Globalization.GregorianCalendar;

    internal static void Keep(Dictionary<string, global::System.DateTime> cache, string s, global::System.DateTime v)
    {
        if (cache.Count > 20000) cache.Clear();
        cache[s] = v;
    }
}

public sealed partial class Date : IComparable<Date>
{
    private readonly global::System.DateTime value;
    public Date(global::System.DateTime value) { this.value = value.Date; }

    public static Date today() => new(UserClock.ToLocal(global::System.DateTime.UtcNow));

    public static Date newInstance(int year, int month, int day) => 
        // Out-of-range months and days roll over, as in Apex.
        Create(year, month, day);
    public static Date valueOf(string value)
    {
        if (value != null && value.Length >= 10)
        {
            var iso = ParsedDates.IsIso(value);
            if (iso && ParsedDates.Days.TryGetValue(value, out var cached)) return new Date(cached);
            if (global::System.DateTime.TryParse(value.Substring(0, 10), out var day))
            {
                if (iso) ParsedDates.Keep(ParsedDates.Days, value, day);
                return new Date(day);
            }
        }
        global::System.DateTime parsed;
        if (value != null && value.Length < 10 && value.Length >= 8 && global::System.DateTime.TryParseExact(value, "yyyy-M-d", null, global::System.Globalization.DateTimeStyles.None, out parsed)) return new Date(parsed);
        if (value == null) throw new NullPointerException("Argument cannot be null.");
        throw new TypeException("Invalid date: " + value);
    }
    public static Date valueOf(object value) => value is Date d ? d : value is Datetime dt ? dt.date() : valueOf(Convert.ToString(value));
    public static Date parse(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) throw new TypeException("Invalid date: " + value);
        var culture = global::System.Globalization.CultureInfo.GetCultureInfo("en-US");
        if (global::System.DateTime.TryParse(value, culture, global::System.Globalization.DateTimeStyles.None, out var parsed))
        {
            return new Date(parsed);
        }

        throw new TypeException("Invalid date: " + value);
    }
    public static int daysInMonth(int year, int month) => global::System.DateTime.DaysInMonth(year, month);
    public static bool isLeapYear(int year) => global::System.DateTime.IsLeapYear(year);

    public int year() => shift == 0 ? value.Year : WideDates.Era(RealYear);
    public int month() => value.Month;
    public int day() => value.Day;
    public Date addDays(int days) => ShiftDays(days);
    public Date addMonths(int months) => Of(WideDates.AddMonths(value, shift, months));
    public Date addYears(int years) => Of(WideDates.AddMonths(value, shift, years * 12));
    public Date toStartOfMonth() => new(new global::System.DateTime(value.Year, value.Month, 1), shift);
    public Date toStartOfWeek() => addDays(-(int)value.DayOfWeek);
    public int daysBetween(Date other) => (int)(other.Ordinal - Ordinal);
    public int dayOfYear() => value.DayOfYear;
    public int daysInMonth() => global::System.DateTime.DaysInMonth(value.Year, month());
    public bool isSameDay(Date other) => other != null && value == other.value && shift == other.shift;
    public int monthsBetween(Date other) => ((other.RealYear - RealYear) * 12) + other.month() - month();
    public string format() => shift == 0 ? value.ToString("yyyy-MM-dd") : WideDates.Text(value, shift, "yyyy-MM-dd");
    public string format(string pattern) => value.ToString(ToNetPattern(pattern));
    public int compareTo(Date other) => CompareTo(other);
    public string toString() => format();

    private static string ToNetPattern(string pattern) =>
        (pattern ?? "yyyy-MM-dd").Replace("EEEE", "dddd").Replace("E", "ddd");
    public Datetime toDatetime() => Datetime.newInstanceGmt(this, Time.newInstance(0, 0, 0, 0));
    public global::System.DateTime toDateTime() => value;
    public override string ToString() => format();

    public int CompareTo(Date other) => shift == 0 && (other?.shift ?? 0) == 0 ? value.CompareTo(other?.value ?? default) : Ordinal.CompareTo(other?.Ordinal ?? 0);
    public static bool operator ==(Date left, Date right) => Equals(left, right);
    public static bool operator !=(Date left, Date right) => !Equals(left, right);
    public static bool operator >(Date left, Date right) => left?.Ordinal > right?.Ordinal;
    public static bool operator <(Date left, Date right) => left?.Ordinal < right?.Ordinal;
    public static bool operator >=(Date left, Date right) => left?.Ordinal >= right?.Ordinal;
    public static bool operator <=(Date left, Date right) => left?.Ordinal <= right?.Ordinal;
    public static Date operator +(Date left, int days) => left.addDays(days);
    public static Date operator -(Date left, int days) => left.addDays(-days);
    public static Date operator +(Date left, long days) => left.addDays((int)days);
    public static Date operator -(Date left, long days) => left.addDays((int)-days);
    public int hashCode() => value.GetHashCode();
    public override bool Equals(object obj) => obj is Date other && value == other.value && shift == other.shift;
    public override int GetHashCode() => shift == 0 ? value.GetHashCode() : Ordinal.GetHashCode();
}

public sealed partial class Time
{
    public int Hour { get; }
    public int Minute { get; }
    public int Second { get; }
    public int Millisecond { get; }
    public Time(int hour, int minute, int second, int millisecond)
    {
        Hour = hour; Minute = minute; Second = second; Millisecond = millisecond;
    }

    public static Time newInstance(int hour, int minute, int second, int millisecond)
    {
        if (hour is >= 0 and < 24 && minute is >= 0 and < 60 && second is >= 0 and < 60 && millisecond is >= 0 and < 1000) return new(hour, minute, second, millisecond);
        // Out-of-range parts carry over and wrap around midnight.
        var total = (((hour * 60L) + minute) * 60 + second) * 1000 + millisecond;
        return new Time(0, 0, 0, 0).addMilliseconds((int)(total % 86400000));
    }
    public int hour() => Hour;
    public int minute() => Minute;
    public int second() => Second;
    public int millisecond() => Millisecond;
    public Time addHours(int hours) => addMilliseconds(hours * 3600000);
    public Time addMinutes(int minutes) => addMilliseconds(minutes * 60000);
    public Time addSeconds(int seconds) => addMilliseconds(seconds * 1000);
    public Time addMilliseconds(int milliseconds)
    {
        const int day = 86400000;
        var total = stamp() + milliseconds;
        total %= day;
        if (total < 0) total += day;
        var ms = total % 1000;
        total /= 1000;
        var sec = total % 60;
        total /= 60;
        var min = total % 60;
        var hour = total / 60;
        return new Time(hour, min, sec, ms);
    }
    public string toString() => Hour.ToString("00") + ":" + Minute.ToString("00") + ":" + Second.ToString("00") + "." + Millisecond.ToString("000") + "Z";
    public override string ToString() => toString();
    private int stamp() => (((Hour * 60) + Minute) * 60 + Second) * 1000 + Millisecond;
    public static bool operator ==(Time left, Time right) => left?.stamp() == right?.stamp();
    public static bool operator !=(Time left, Time right) => !(left == right);
    public static bool operator >(Time left, Time right) => left?.stamp() > right?.stamp();
    public static bool operator <(Time left, Time right) => left?.stamp() < right?.stamp();
    public static bool operator >=(Time left, Time right) => left?.stamp() >= right?.stamp();
    public static bool operator <=(Time left, Time right) => left?.stamp() <= right?.stamp();
    public override bool Equals(object obj) => obj is Time other && stamp() == other.stamp();
    public override int GetHashCode() => stamp();
}

public sealed partial class Datetime : IComparable<Datetime>
{
    private readonly global::System.DateTime value;
    public Datetime(global::System.DateTime value) { this.value = global::System.DateTime.SpecifyKind(value, global::System.DateTimeKind.Utc); }

    public static Datetime now()
    {
        var utc = global::System.DateTime.UtcNow;
        return new(new global::System.DateTime(utc.Year, utc.Month, utc.Day, utc.Hour, utc.Minute, utc.Second, global::System.DateTimeKind.Utc));
    }
    public static Datetime newInstance(long milliseconds) => FromMs(milliseconds);
    public static Datetime newInstance(Date date, Time time) => UserClock.FromLocal(newInstanceGmt(date, time));
    public static Datetime newInstanceGmt(Date date, Time time) =>
        new(new global::System.DateTime(date.toDateTime().Year, date.month(), date.day(), time.hour(), time.minute(), time.second(), time.millisecond(), global::System.DateTimeKind.Utc), date.shift);
    public static Datetime newInstanceGmt(int year, int month, int day) => newInstanceGmt(Date.newInstance(year, month, day), Time.newInstance(0, 0, 0, 0));
    public static Datetime newInstanceGmt(int year, int month, int day, int hour, int minute, int second) =>
        QueueableState.Rolled(newInstanceGmt(year, month, day), hour, minute, second);
    public static Datetime newInstance(int year, int month, int day, int hour, int minute, int second) =>
        UserClock.FromLocal(newInstanceGmt(year, month, day, hour, minute, second));
    public static Datetime valueOf(string value) => valueOfGmt(value);
    public static Datetime parse(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) throw new TypeException("Invalid datetime: " + value);
        var culture = global::System.Globalization.CultureInfo.GetCultureInfo("en-US");
        if (global::System.DateTime.TryParse(value, culture, global::System.Globalization.DateTimeStyles.None, out var parsed))
        {
            return UserClock.FromLocal(new Datetime(parsed));
        }

        throw new TypeException("Invalid datetime: " + value);
    }
    public static Datetime parseGmt(string value) => valueOfGmt(value);
    public static Datetime valueOfGmt(string value)
    {
        var iso = ParsedDates.IsIso(value);
        if (iso && ParsedDates.Moments.TryGetValue(value, out var cached)) return new Datetime(cached);
        if (!global::System.DateTime.TryParse(value.Replace("T", " ").TrimEnd('Z'), null, global::System.Globalization.DateTimeStyles.AssumeUniversal | global::System.Globalization.DateTimeStyles.AdjustToUniversal, out var parsed))
            throw new TypeException("Invalid date/time: " + value);
        if (iso) ParsedDates.Keep(ParsedDates.Moments, value, parsed);
        return new Datetime(parsed);
    }

    public Date date() => new(Local, shift);
    public Date dateGmt() => new(value, shift);
    public int year() => shift == 0 ? Local.Year : WideDates.Era(RealYear(Local));
    public int month() => Local.Month;
    public int day() => Local.Day;
    public int hour() => Local.Hour;
    public int minute() => Local.Minute;
    public int second() => Local.Second;
    public int yearGmt() => shift == 0 ? value.Year : WideDates.Era(RealYear(value));
    public int monthGmt() => value.Month;
    public int dayGmt() => value.Day;
    public int hourGmt() => value.Hour;
    public int minuteGmt() => value.Minute;
    public int secondGmt() => value.Second;
    public int millisecond() => value.Millisecond;
    public int millisecondGmt() => value.Millisecond;
    public Time time() => Time.newInstance(Local.Hour, Local.Minute, value.Second, value.Millisecond);
    public Time timeGmt() => Time.newInstance(value.Hour, value.Minute, value.Second, value.Millisecond);
    public string formatLong() => format();
    public Datetime addDays(int days) => Shift(days * TimeSpan.TicksPerDay);
    public Datetime addHours(int hours) => Shift(hours * TimeSpan.TicksPerHour);
    public Datetime addMinutes(int minutes) => Shift(minutes * TimeSpan.TicksPerMinute);
    public Datetime addSeconds(int seconds) => Shift(seconds * TimeSpan.TicksPerSecond);
    public Datetime addMonths(int months) => Of(WideDates.AddMonths(value, shift, months));
    public Datetime addYears(int years) => Of(WideDates.AddMonths(value, shift, years * 12));
    public long getTime() => new DateTimeOffset(value).ToUnixTimeMilliseconds() - shift * WideDates.CycleMs;
    public int compareTo(Datetime other) => CompareTo(other);
    public string format() => shift == 0 ? Local.ToString("yyyy-MM-dd HH:mm:ss") : WideDates.Text(Local, shift, "yyyy-MM-dd HH:mm:ss");
    public string format(string pattern) => Local.ToString(ToNetPattern(pattern));
    public string formatGmt(string pattern) => value.ToString(ToNetPattern(pattern));

    private static string ToNetPattern(string pattern) =>
        (pattern ?? "yyyy-MM-dd HH:mm:ss").Replace("EEEE", "dddd").Replace("E", "ddd");
    public override string ToString() => GmtText();
    public global::System.DateTime toDateTime() => value;

    public int CompareTo(Datetime other) => shift == 0 && (other?.shift ?? 0) == 0 ? value.CompareTo(other?.value ?? default) : Order.CompareTo(other?.Order ?? 0);
    public static bool operator ==(Datetime left, Datetime right) => Equals(left, right);
    public static bool operator !=(Datetime left, Datetime right) => !Equals(left, right);
    public static bool operator >(Datetime left, Datetime right) => left?.Order > right?.Order;
    public static bool operator <(Datetime left, Datetime right) => left?.Order < right?.Order;
    public static bool operator >=(Datetime left, Datetime right) => left?.Order >= right?.Order;
    public static bool operator <=(Datetime left, Datetime right) => left?.Order <= right?.Order;
    public static implicit operator Datetime(Date date) => date == null ? null : date.toDatetime();
    public static bool operator <(Datetime left, Date right) => left < (Datetime)right;
    public static bool operator >(Datetime left, Date right) => left > (Datetime)right;
    public static bool operator <=(Datetime left, Date right) => left <= (Datetime)right;
    public static bool operator >=(Datetime left, Date right) => left >= (Datetime)right;
    public static bool operator <(Date left, Datetime right) => (Datetime)left < right;
    public static bool operator >(Date left, Datetime right) => (Datetime)left > right;
    public static bool operator <=(Date left, Datetime right) => (Datetime)left <= right;
    public static bool operator >=(Date left, Datetime right) => (Datetime)left >= right;
    public int hashCode() => value.GetHashCode();
    public override bool Equals(object obj) => obj is Datetime other && value == other.value && shift == other.shift;
    public override int GetHashCode() => shift == 0 ? value.GetHashCode() : Order.GetHashCode();
}
