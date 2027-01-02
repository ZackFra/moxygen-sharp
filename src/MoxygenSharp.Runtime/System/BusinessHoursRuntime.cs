using Apex.SObjects;

namespace Apex.System;

internal static partial class BusinessHoursRuntime
{
    private static readonly string[] StartFields =
    {
        "SundayStartTime", "MondayStartTime", "TuesdayStartTime", "WednesdayStartTime",
        "ThursdayStartTime", "FridayStartTime", "SaturdayStartTime"
    };

    private static readonly string[] EndFields =
    {
        "SundayEndTime", "MondayEndTime", "TuesdayEndTime", "WednesdayEndTime",
        "ThursdayEndTime", "FridayEndTime", "SaturdayEndTime"
    };

    public static bool IsWithin(ID businessHoursId, Datetime target)
    {
        Wide24DCheck(businessHoursId, target, "Target");

        var hours = Load(businessHoursId);
        RefreshHolidays();
        return IsOpen(hours, ToLocal(hours, target));
    }

    public static Datetime NextStartDate(ID businessHoursId, Datetime target)
    {
        Wide24DCheck(businessHoursId, target, "Target");

        var hours = Load(businessHoursId);
        if (!IsActive(hours))
        {
            return null;
        }

        RefreshHolidays();
        var local = ToLocal(hours, target);
        if (IsOpen(hours, local))
        {
            return target;
        }

        var next = FindNextStart(hours, local);
        return next == null ? null : FromLocal(hours, next.Value);
    }

    public static Datetime Add(ID businessHoursId, Datetime startDate, long intervalMilliseconds)
    {
        Wide24DCheck(businessHoursId, startDate, "Start");

        var hours = Load(businessHoursId);
        var remaining = Wide24DAlwaysOpen(hours) ? intervalMilliseconds : intervalMilliseconds / 60000L * 60000L;
        if (remaining == 0 || !IsActive(hours))
        {
            return startDate;
        }

        RefreshHolidays();
        var local = ToLocal(hours, startDate);
        return FromLocal(hours, Walk(hours, local, remaining));
    }

    public static long Diff(ID businessHoursId, Datetime startDate, Datetime endDate)
    {
        Wide24DCheck(businessHoursId, startDate, "Start");
        Wide24DCheck(businessHoursId, endDate, "End");

        var hours = Load(businessHoursId);
        if (!IsActive(hours))
        {
            return 0;
        }

        RefreshHolidays();
        var start = ToLocal(hours, startDate);
        var end = ToLocal(hours, endDate);
        if (end < start)
        {
            return -DiffLocal(hours, end, start);
        }

        return DiffLocal(hours, start, end);
    }

    private static SObject Load(ID businessHoursId)
    {
        if (businessHoursId == null)
        {
            throw new MathException(Wide24DMissing);
        }

        EnsureSeeded();
        var record = LocalDatabase.GetById(businessHoursId);
        if (record == null || !string.Equals(record.ApiName, "BusinessHours", StringComparison.OrdinalIgnoreCase))
        {
            throw new MathException(Wide24DMissing);
        }

        return record;
    }

    private static void EnsureSeeded()
    {
        var defaultId = ID.valueOf("01m000000000001");
        if (LocalDatabase.GetById(defaultId) != null)
        {
            return;
        }

        LocalDatabase.QueryHandler?.Invoke("SELECT Id FROM BusinessHours WHERE IsDefault = true", new Map<string, object>());
    }

    private static bool IsActive(SObject hours) => hours.get("IsActive") is bool active && active;

    private static bool IsOpen(SObject hours, global::System.DateTime local)
    {
        if (!IsWeekdayOpen(hours, local))
        {
            return false;
        }

        // Salesforce 24-hour business hours stay open on holidays.
        if (Window(hours, (int)local.DayOfWeek).AllDay)
        {
            return true;
        }

        return !HolidayCloses(hours, local);
    }

    private static bool IsWeekdayOpen(SObject hours, global::System.DateTime local)
    {
        if (!IsActive(hours))
        {
            return false;
        }

        var time = local.TimeOfDay;
        if (Contains(Window(hours, (int)local.DayOfWeek), time, overnightMorning: false))
        {
            return true;
        }

        var previous = Window(hours, ((int)local.DayOfWeek + 6) % 7);
        return previous.Overnight && time < previous.End;
    }

    private static bool Contains(DayWindow window, TimeSpan time, bool overnightMorning)
    {
        if (window.Closed)
        {
            return false;
        }

        if (window.AllDay)
        {
            return true;
        }

        if (window.Overnight)
        {
            return overnightMorning ? time < window.End : time >= window.Start;
        }

        return time >= window.Start && time < window.End;
    }

    private static global::System.DateTime? FindNextStart(SObject hours, global::System.DateTime local)
    {
        global::System.DateTime? best = null;
        for (var offset = -1; offset <= 32; offset++)
        {
            foreach (var interval in OpenIntervals(hours, local.Date.AddDays(offset)))
            {
                if (interval.Start > local && (best == null || interval.Start < best.Value))
                {
                    best = interval.Start;
                }
            }
        }

        return best;
    }

    private static global::System.DateTime Walk(SObject hours, global::System.DateTime local, long remainingMs)
    {
        if (Wide24DAlwaysOpen(hours)) return local.AddMilliseconds(remainingMs);
        var cursor = local;
        var guard = 0;
        if (remainingMs < 0)
        {
            remainingMs = -remainingMs;
            while (remainingMs > 0 && guard++ < 10000)
            {
                if (!IsOpen(hours, cursor.AddMilliseconds(-1)))
                {
                    var previous = FindPreviousOpen(hours, cursor);
                    if (previous == null)
                    {
                        return cursor;
                    }

                    cursor = previous.Value;
                }

                var start = CurrentWindowStart(hours, cursor);
                if (start == null)
                {
                    return cursor;
                }

                var available = (long)(cursor - start.Value).TotalMilliseconds;
                if (available <= 0)
                {
                    cursor = cursor.AddMilliseconds(-1);
                    continue;
                }

                if (remainingMs <= available)
                {
                    return cursor.AddMilliseconds(-remainingMs);
                }

                remainingMs -= available;
                cursor = start.Value;
            }

            return cursor;
        }

        while (remainingMs > 0 && guard++ < 10000)
        {
            if (!IsOpen(hours, cursor))
            {
                var next = FindNextStart(hours, cursor);
                if (next == null)
                {
                    return cursor;
                }

                cursor = next.Value;
            }

            var end = CurrentWindowEnd(hours, cursor);
            if (end == null)
            {
                return cursor;
            }

            var available = (long)(end.Value - cursor).TotalMilliseconds;
            if (available <= 0)
            {
                cursor = end.Value;
                continue;
            }

            if (remainingMs <= available)
            {
                return cursor.AddMilliseconds(remainingMs);
            }

            remainingMs -= available;
            cursor = end.Value;
        }

        return cursor;
    }

    private static long DiffLocal(SObject hours, global::System.DateTime start, global::System.DateTime end)
    {
        if (Wide24DAlwaysOpen(hours)) return (long)(end - start).TotalMilliseconds;
        long total = 0;
        var cursor = start;
        var guard = 0;
        while (cursor < end && guard++ < 10000)
        {
            if (!IsOpen(hours, cursor))
            {
                var next = FindNextStart(hours, cursor);
                if (next == null || next.Value >= end)
                {
                    break;
                }

                cursor = next.Value;
                continue;
            }

            var windowEnd = CurrentWindowEnd(hours, cursor) ?? end;
            var sliceEnd = windowEnd < end ? windowEnd : end;
            if (sliceEnd > cursor)
            {
                total += (long)(sliceEnd - cursor).TotalMilliseconds;
            }

            cursor = sliceEnd;
        }

        return total;
    }

    private static global::System.DateTime? CurrentWindowEnd(SObject hours, global::System.DateTime local)
    {
        foreach (var interval in NearbyOpenIntervals(hours, local))
        {
            if (local >= interval.Start && local < interval.End)
            {
                return interval.End;
            }
        }

        return null;
    }

    private static global::System.DateTime? CurrentWindowStart(SObject hours, global::System.DateTime local)
    {
        var probe = local.AddMilliseconds(-1);
        foreach (var interval in NearbyOpenIntervals(hours, probe))
        {
            if (probe >= interval.Start && probe < interval.End)
            {
                return interval.Start;
            }
        }

        return null;
    }

    private static List<OpenInterval> NearbyOpenIntervals(SObject hours, global::System.DateTime local)
    {
        var intervals = new List<OpenInterval>();
        intervals.AddRange(OpenIntervals(hours, local.Date.AddDays(-1)));
        intervals.AddRange(OpenIntervals(hours, local.Date));
        intervals.AddRange(OpenIntervals(hours, local.Date.AddDays(1)));
        return intervals;
    }

    private static List<OpenInterval> OpenIntervals(SObject hours, global::System.DateTime day)
    {
        var intervals = new List<OpenInterval>();
        AddWeekdayInterval(hours, day, intervals);
        // 24-hour days ignore holidays, matching Salesforce BusinessHours.
        if (!Window(hours, (int)day.DayOfWeek).AllDay)
        {
            SubtractHolidays(hours, intervals, day);
        }

        return intervals;
    }

    private static void AddWeekdayInterval(SObject hours, global::System.DateTime day, List<OpenInterval> intervals)
    {
        if (!IsActive(hours))
        {
            return;
        }

        var window = Window(hours, (int)day.DayOfWeek);
        if (window.Closed)
        {
            return;
        }

        if (window.AllDay)
        {
            intervals.Add(new OpenInterval(day, day.AddDays(1)));
            return;
        }

        if (window.Overnight)
        {
            intervals.Add(new OpenInterval(day.Add(window.Start), day.AddDays(1).Add(window.End)));
            return;
        }

        intervals.Add(new OpenInterval(day.Add(window.Start), day.Add(window.End)));
    }

    private static void SubtractHolidays(SObject hours, List<OpenInterval> intervals, global::System.DateTime day)
    {
        foreach (var holiday in HolidayClosures())
        {
            if (!holiday.AppliesTo(hours))
            {
                continue;
            }

            foreach (var candidate in new[] { day.AddDays(-1), day, day.AddDays(1) })
            {
                if (!holiday.AppliesOn(candidate))
                {
                    continue;
                }

                var closed = holiday.IntervalOn(candidate);
                for (var i = intervals.Count - 1; i >= 0; i--)
                {
                    var current = intervals[i];
                    if (closed.End <= current.Start || closed.Start >= current.End)
                    {
                        continue;
                    }

                    intervals.RemoveAt(i);
                    if (closed.Start > current.Start)
                    {
                        intervals.Add(new OpenInterval(current.Start, closed.Start));
                    }

                    if (closed.End < current.End)
                    {
                        intervals.Add(new OpenInterval(closed.End, current.End));
                    }
                }
            }
        }
    }

    private static bool HolidayCloses(SObject hours, global::System.DateTime local)
    {
        foreach (var holiday in HolidayClosures())
        {
            if (!holiday.AppliesTo(hours) || !holiday.AppliesOn(local.Date))
            {
                continue;
            }

            var closed = holiday.IntervalOn(local.Date);
            if (local >= closed.Start && local < closed.End)
            {
                return true;
            }
        }

        return false;
    }

    private static List<HolidayClosure> holidayCache;

    private static void RefreshHolidays()
    {
        holidayCache = LoadHolidays();
    }

    private static List<HolidayClosure> HolidayClosures() => holidayCache ?? LoadHolidays();

    private static List<HolidayClosure> LoadHolidays()
    {
        var closures = new List<HolidayClosure>();
        List<SObject> rows;
        try
        {
            rows = LocalDatabase.QueryHandler?.Invoke(
                "SELECT Id, Name, ActivityDate, IsAllDay, StartTimeInMinutes, EndTimeInMinutes, IsRecurrence, RecurrenceType, RecurrenceInterval, RecurrenceDayOfMonth, RecurrenceDayOfWeekMask, RecurrenceInstance, RecurrenceMonthOfYear, RecurrenceStartDate, RecurrenceEndDateOnly FROM Holiday",
                new Map<string, object>()) ?? new List<SObject>();
        }
        catch (Exception)
        {
            return closures;
        }

        foreach (var row in rows)
        {
            var startMinutes = AsInt(row.get("StartTimeInMinutes"));
            var endMinutes = AsInt(row.get("EndTimeInMinutes"));
            var allDay = row.get("IsAllDay") is bool allDayFlag
                ? allDayFlag
                : startMinutes == null || endMinutes == null;
            if (!allDay && (startMinutes == null || endMinutes == null || endMinutes <= startMinutes))
            {
                continue;
            }

            var closure = HolidayClosure.FromRow(row, allDay, startMinutes ?? 0, endMinutes ?? 0);
            if (closure != null)
            {
                closures.Add(closure);
            }
        }

        return closures;
    }

    private static DateTime? AsDate(object value)
    {
        if (value is Date date)
        {
            return date.toDateTime().Date;
        }

        if (value is Datetime datetime)
        {
            return datetime.date().toDateTime().Date;
        }

        if (value is global::System.DateTime net)
        {
            return net.Date;
        }

        if (value is string text && !string.IsNullOrWhiteSpace(text) &&
            global::System.DateTime.TryParse(text, out var parsed))
        {
            return parsed.Date;
        }

        return null;
    }

    private static int? AsInt(object value)
    {
        if (value == null)
        {
            return null;
        }

        try
        {
            return Convert.ToInt32(value);
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static global::System.DateTime? FindPreviousOpen(SObject hours, global::System.DateTime local)
    {
        var cursor = local.AddMilliseconds(-1);
        for (var i = 0; i < 14 * 24 * 60; i++)
        {
            if (IsOpen(hours, cursor))
            {
                var end = CurrentWindowEnd(hours, cursor);
                return end ?? cursor;
            }

            cursor = cursor.AddMinutes(-1);
        }

        return null;
    }

    private static DayWindow Window(SObject hours, int dayOfWeek)
    {
        var start = AsTime(hours.get(StartFields[dayOfWeek]));
        var end = AsTime(hours.get(EndFields[dayOfWeek]));
        if (start == null || end == null)
        {
            return DayWindow.ClosedDay;
        }

        var startSpan = new TimeSpan(0, start.hour(), start.minute(), start.second(), start.millisecond());
        var endSpan = new TimeSpan(0, end.hour(), end.minute(), end.second(), end.millisecond());
        if (startSpan == TimeSpan.Zero && endSpan == TimeSpan.Zero)
        {
            return DayWindow.AllDayWindow;
        }

        if (startSpan == endSpan)
        {
            return DayWindow.ClosedDay;
        }

        return new DayWindow
        {
            Start = startSpan,
            End = endSpan,
            Overnight = endSpan < startSpan
        };
    }

    private static Time AsTime(object value)
    {
        if (value is Time time)
        {
            return time;
        }

        if (value is string text && !string.IsNullOrWhiteSpace(text))
        {
            var trimmed = text.Trim().TrimEnd('Z');
            var parts = trimmed.Split(':', '.');
            if (parts.Length >= 2 &&
                int.TryParse(parts[0], out var hour) &&
                int.TryParse(parts[1], out var minute))
            {
                var second = parts.Length > 2 && int.TryParse(parts[2], out var parsedSecond) ? parsedSecond : 0;
                var millisecond = parts.Length > 3 && int.TryParse(parts[3], out var parsedMs) ? parsedMs : 0;
                return Time.newInstance(hour, minute, second, millisecond);
            }
        }

        return null;
    }

    private static global::System.DateTime ToLocal(SObject hours, Datetime value)
    {
        var utc = global::System.DateTime.SpecifyKind(value.toDateTime(), global::System.DateTimeKind.Utc);
        return global::System.TimeZoneInfo.ConvertTimeFromUtc(utc, ResolveZone(hours.get("TimeZoneSidKey") as string));
    }

    private static Datetime FromLocal(SObject hours, global::System.DateTime local)
    {
        var zone = ResolveZone(hours.get("TimeZoneSidKey") as string);
        var unspecified = global::System.DateTime.SpecifyKind(local, global::System.DateTimeKind.Unspecified);
        try
        {
            return new Datetime(global::System.TimeZoneInfo.ConvertTimeToUtc(unspecified, zone));
        }
        catch (ArgumentException)
        {
            return new Datetime(global::System.TimeZoneInfo.ConvertTimeToUtc(unspecified.AddHours(1), zone));
        }
    }

    private static global::System.TimeZoneInfo ResolveZone(string timeZoneSidKey)
    {
        if (string.IsNullOrWhiteSpace(timeZoneSidKey) ||
            string.Equals(timeZoneSidKey, "GMT", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(timeZoneSidKey, "UTC", StringComparison.OrdinalIgnoreCase))
        {
            return global::System.TimeZoneInfo.Utc;
        }

        try
        {
            return global::System.TimeZoneInfo.FindSystemTimeZoneById(timeZoneSidKey);
        }
        catch (TimeZoneNotFoundException)
        {
            return global::System.TimeZoneInfo.Utc;
        }
        catch (InvalidTimeZoneException)
        {
            return global::System.TimeZoneInfo.Utc;
        }
    }

    private sealed class DayWindow
    {
        public static readonly DayWindow ClosedDay = new() { Closed = true };
        public static readonly DayWindow AllDayWindow = new() { AllDay = true };

        public bool Closed { get; init; }
        public bool AllDay { get; init; }
        public bool Overnight { get; init; }
        public TimeSpan Start { get; init; }
        public TimeSpan End { get; init; }
    }

    private readonly struct OpenInterval
    {
        public OpenInterval(global::System.DateTime start, global::System.DateTime end)
        {
            Start = start;
            End = end;
        }

        public global::System.DateTime Start { get; }
        public global::System.DateTime End { get; }
    }

    private sealed class HolidayClosure
    {
        private HolidayClosure(
            SObject row,
            global::System.DateTime? date,
            bool allDay,
            int startMinutes,
            int endMinutes,
            RecurrenceRule recurrence)
        {
            Row = row;
            Date = date?.Date;
            AllDay = allDay;
            StartMinutes = startMinutes;
            EndMinutes = endMinutes;
            Recurrence = recurrence;
        }

        public SObject Row { get; }
        public global::System.DateTime? Date { get; }
        public bool AllDay { get; }
        public int StartMinutes { get; }
        public int EndMinutes { get; }
        public RecurrenceRule Recurrence { get; }

        public static HolidayClosure FromRow(SObject row, bool allDay, int startMinutes, int endMinutes)
        {
            var activityDate = AsDate(row.get("ActivityDate"));
            if (row.get("IsRecurrence") is bool recurring && recurring)
            {
                var rule = RecurrenceRule.FromRow(row, activityDate);
                if (rule != null)
                {
                    return new HolidayClosure(row, null, allDay, startMinutes, endMinutes, rule);
                }
            }

            if (activityDate == null)
            {
                return null;
            }

            return new HolidayClosure(row, activityDate, allDay, startMinutes, endMinutes, null);
        }

        public bool AppliesTo(SObject hours)
        {
            var names = BusinessHoursSettings.BusinessHoursFor(Row);
            if (names == null)
            {
                // Holidays with no BusinessHoursSettings association keep the
                // local default of applying to every business hours record.
                return true;
            }

            var hoursName = hours?.get("Name") as string;
            return hoursName != null && names.Contains(hoursName);
        }

        public bool AppliesOn(global::System.DateTime day)
        {
            day = day.Date;
            if (Recurrence != null)
            {
                return Recurrence.Matches(day);
            }

            return Date != null && day == Date.Value;
        }

        public OpenInterval IntervalOn(global::System.DateTime day)
        {
            day = day.Date;
            if (AllDay)
            {
                return new OpenInterval(day, day.AddDays(1));
            }

            return new OpenInterval(day.AddMinutes(StartMinutes), day.AddMinutes(EndMinutes));
        }
    }

    private sealed class RecurrenceRule
    {
        private RecurrenceRule(
            string type,
            int interval,
            int? dayOfMonth,
            int? dayOfWeekMask,
            string instance,
            int? monthOfYear,
            global::System.DateTime start,
            global::System.DateTime? end)
        {
            Type = type;
            Interval = interval;
            DayOfMonth = dayOfMonth;
            DayOfWeekMask = dayOfWeekMask;
            Instance = instance;
            MonthOfYear = monthOfYear;
            Start = start.Date;
            End = end?.Date;
        }

        public string Type { get; }
        public int Interval { get; }
        public int? DayOfMonth { get; }
        public int? DayOfWeekMask { get; }
        public string Instance { get; }
        public int? MonthOfYear { get; }
        public global::System.DateTime Start { get; }
        public global::System.DateTime? End { get; }

        public static RecurrenceRule FromRow(SObject row, global::System.DateTime? activityDate)
        {
            var type = AsString(row.get("RecurrenceType"));
            if (string.IsNullOrWhiteSpace(type))
            {
                return null;
            }

            var start = AsDate(row.get("RecurrenceStartDate")) ?? activityDate;
            if (start == null)
            {
                return null;
            }

            var interval = AsInt(row.get("RecurrenceInterval")) ?? 1;
            if (interval < 1)
            {
                interval = 1;
            }

            var dayOfMonth = AsInt(row.get("RecurrenceDayOfMonth"));
            var mask = AsInt(row.get("RecurrenceDayOfWeekMask"));
            var instance = AsString(row.get("RecurrenceInstance"));
            var month = MonthNumber(AsString(row.get("RecurrenceMonthOfYear")));
            var end = AsDate(row.get("RecurrenceEndDateOnly"));

            switch (type)
            {
                case "RecursDaily":
                    break;
                case "RecursEveryWeekday":
                    mask ??= 62;
                    break;
                case "RecursWeekly":
                    if (mask == null)
                    {
                        return null;
                    }

                    break;
                case "RecursMonthly":
                    if (dayOfMonth == null || dayOfMonth < 1 || dayOfMonth > 31)
                    {
                        return null;
                    }

                    break;
                case "RecursMonthlyNth":
                    if (mask == null || string.IsNullOrWhiteSpace(instance))
                    {
                        return null;
                    }

                    break;
                case "RecursYearly":
                    if (dayOfMonth == null || dayOfMonth < 1 || dayOfMonth > 31 || month == null)
                    {
                        return null;
                    }

                    break;
                case "RecursYearlyNth":
                    if (mask == null || string.IsNullOrWhiteSpace(instance) || month == null)
                    {
                        return null;
                    }

                    break;
                default:
                    return null;
            }

            return new RecurrenceRule(type, interval, dayOfMonth, mask, instance, month, start.Value, end);
        }

        public bool Matches(global::System.DateTime day)
        {
            day = day.Date;
            if (day < Start)
            {
                return false;
            }

            if (End != null && day > End.Value)
            {
                return false;
            }

            switch (Type)
            {
                case "RecursDaily":
                    return (day - Start).Days % Interval == 0;
                case "RecursEveryWeekday":
                    return MaskContains(DayOfWeekMask ?? 62, day.DayOfWeek);
                case "RecursWeekly":
                    return MatchesWeekly(day);
                case "RecursMonthly":
                    return MatchesMonthly(day);
                case "RecursMonthlyNth":
                    return MatchesMonthlyNth(day);
                case "RecursYearly":
                    return MatchesYearly(day);
                case "RecursYearlyNth":
                    return MatchesYearlyNth(day);
                default:
                    return false;
            }
        }

        private bool MatchesWeekly(global::System.DateTime day)
        {
            if (!MaskContains(DayOfWeekMask ?? 0, day.DayOfWeek))
            {
                return false;
            }

            var first = Start;
            while (first.DayOfWeek != day.DayOfWeek)
            {
                first = first.AddDays(1);
            }

            var days = (day - first).Days;
            return days >= 0 && days % (Interval * 7) == 0;
        }

        private bool MatchesMonthly(global::System.DateTime day)
        {
            if (DayOfMonth == null || day.Day != DayOfMonth.Value)
            {
                return false;
            }

            var first = FirstMonthlyOccurrence();
            if (first == null)
            {
                return false;
            }

            var months = MonthDelta(first.Value, day);
            return months >= 0 && months % Interval == 0;
        }

        private bool MatchesMonthlyNth(global::System.DateTime day)
        {
            if (!MaskContains(DayOfWeekMask ?? 0, day.DayOfWeek) || !MatchesInstance(day, Instance))
            {
                return false;
            }

            var first = FirstMonthlyNthOccurrence(day.DayOfWeek);
            if (first == null)
            {
                return false;
            }

            var months = MonthDelta(first.Value, day);
            return months >= 0 && months % Interval == 0;
        }

        private bool MatchesYearly(global::System.DateTime day)
        {
            if (DayOfMonth == null || MonthOfYear == null || day.Month != MonthOfYear.Value || day.Day != DayOfMonth.Value)
            {
                return false;
            }

            var first = FirstYearlyOccurrence();
            if (first == null)
            {
                return false;
            }

            var years = day.Year - first.Value.Year;
            return years >= 0 && years % Interval == 0;
        }

        private bool MatchesYearlyNth(global::System.DateTime day)
        {
            if (MonthOfYear == null ||
                day.Month != MonthOfYear.Value ||
                !MaskContains(DayOfWeekMask ?? 0, day.DayOfWeek) ||
                !MatchesInstance(day, Instance))
            {
                return false;
            }

            var first = FirstYearlyNthOccurrence(day.DayOfWeek);
            if (first == null)
            {
                return false;
            }

            var years = day.Year - first.Value.Year;
            return years >= 0 && years % Interval == 0;
        }

        private global::System.DateTime? FirstMonthlyOccurrence()
        {
            if (DayOfMonth == null)
            {
                return null;
            }

            var cursor = new global::System.DateTime(Start.Year, Start.Month, 1);
            for (var i = 0; i < 48; i++)
            {
                if (DayOfMonth.Value <= global::System.DateTime.DaysInMonth(cursor.Year, cursor.Month))
                {
                    var candidate = new global::System.DateTime(cursor.Year, cursor.Month, DayOfMonth.Value);
                    if (candidate >= Start)
                    {
                        return candidate;
                    }
                }

                cursor = cursor.AddMonths(1);
            }

            return null;
        }

        private global::System.DateTime? FirstMonthlyNthOccurrence(global::System.DayOfWeek dayOfWeek)
        {
            var cursor = Start;
            for (var i = 0; i < 400; i++)
            {
                if (cursor.DayOfWeek == dayOfWeek && MatchesInstance(cursor, Instance))
                {
                    return cursor;
                }

                cursor = cursor.AddDays(1);
            }

            return null;
        }

        private global::System.DateTime? FirstYearlyOccurrence()
        {
            if (DayOfMonth == null || MonthOfYear == null)
            {
                return null;
            }

            for (var year = Start.Year; year <= Start.Year + 8; year++)
            {
                if (DayOfMonth.Value > global::System.DateTime.DaysInMonth(year, MonthOfYear.Value))
                {
                    continue;
                }

                var candidate = new global::System.DateTime(year, MonthOfYear.Value, DayOfMonth.Value);
                if (candidate >= Start)
                {
                    return candidate;
                }
            }

            return null;
        }

        private global::System.DateTime? FirstYearlyNthOccurrence(global::System.DayOfWeek dayOfWeek)
        {
            if (MonthOfYear == null)
            {
                return null;
            }

            for (var year = Start.Year; year <= Start.Year + 8; year++)
            {
                var days = global::System.DateTime.DaysInMonth(year, MonthOfYear.Value);
                for (var day = 1; day <= days; day++)
                {
                    var candidate = new global::System.DateTime(year, MonthOfYear.Value, day);
                    if (candidate < Start)
                    {
                        continue;
                    }

                    if (candidate.DayOfWeek == dayOfWeek && MatchesInstance(candidate, Instance))
                    {
                        return candidate;
                    }
                }
            }

            return null;
        }

        private static int MonthDelta(global::System.DateTime start, global::System.DateTime day) =>
            (day.Year - start.Year) * 12 + (day.Month - start.Month);

        private static bool MaskContains(int mask, global::System.DayOfWeek dayOfWeek) =>
            (mask & (1 << (int)dayOfWeek)) != 0;

        private static bool MatchesInstance(global::System.DateTime day, string instance)
        {
            if (string.IsNullOrWhiteSpace(instance))
            {
                return false;
            }

            switch (instance)
            {
                case "First":
                    return day.Day <= 7;
                case "Second":
                    return day.Day >= 8 && day.Day <= 14;
                case "Third":
                    return day.Day >= 15 && day.Day <= 21;
                case "Fourth":
                    return day.Day >= 22 && day.Day <= 28;
                case "Last":
                    return global::System.DateTime.DaysInMonth(day.Year, day.Month) - day.Day < 7;
                default:
                    return false;
            }
        }

        internal static int? MonthOf(string month) => MonthNumber(month);

        private static int? MonthNumber(string month)
        {
            if (string.IsNullOrWhiteSpace(month))
            {
                return null;
            }

            switch (month.Trim())
            {
                case "January":
                    return 1;
                case "February":
                    return 2;
                case "March":
                    return 3;
                case "April":
                    return 4;
                case "May":
                    return 5;
                case "June":
                    return 6;
                case "July":
                    return 7;
                case "August":
                    return 8;
                case "September":
                    return 9;
                case "October":
                    return 10;
                case "November":
                    return 11;
                case "December":
                    return 12;
                default:
                    return null;
            }
        }
    }

    private static string AsString(object value) => value as string;

    public static string ValidateHoliday(SObject record, bool updating)
    {
        if (record == null || !string.Equals(record.ApiName, "Holiday", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        SObject stored = null;
        if (updating && record.Id != null)
        {
            stored = LocalDatabase.GetById(record.Id);
        }

        var merged = MergeHoliday(stored, record);
        if (updating && stored != null && record.getPopulatedFieldsAsMap().containsKey("IsRecurrence"))
        {
            var incoming = AsBool(record.get("IsRecurrence"));
            var previous = AsBool(stored.get("IsRecurrence")) ?? false;
            if (incoming != null && incoming.Value != previous)
            {
                return "IsRecurrence cannot be updated";
            }
        }

        var recurring = AsBool(merged.get("IsRecurrence")) ?? false;
        if (!recurring)
        {
            return null;
        }

        var type = AsString(merged.get("RecurrenceType"));
        if (string.IsNullOrWhiteSpace(type))
        {
            return "Required fields are missing: [RecurrenceType]";
        }

        var start = AsDate(merged.get("RecurrenceStartDate"));
        if (start == null)
        {
            return "Required fields are missing: [RecurrenceStartDate]";
        }

        var interval = AsInt(merged.get("RecurrenceInterval"));
        if (interval == null && type is "RecursYearly" or "RecursYearlyNth" or "RecursEveryWeekday") interval = 1;
        if (interval == null || interval < 1)
        {
            return "Required fields are missing: [RecurrenceInterval]";
        }

        var end = AsDate(merged.get("RecurrenceEndDateOnly"));
        if (end != null && end < start)
        {
            return "RecurrenceStartDate must be before RecurrenceEndDateOnly";
        }

        var dayOfMonth = AsInt(merged.get("RecurrenceDayOfMonth"));
        var mask = AsInt(merged.get("RecurrenceDayOfWeekMask"));
        var instance = AsString(merged.get("RecurrenceInstance"));
        var month = MonthNumber(AsString(merged.get("RecurrenceMonthOfYear")));

        switch (type)
        {
            case "RecursDaily":
            case "RecursEveryWeekday":
                return null;
            case "RecursWeekly":
                return mask == null ? "Required fields are missing: [RecurrenceDayOfWeekMask]" : null;
            case "RecursMonthly":
                return dayOfMonth == null || dayOfMonth < 1 || dayOfMonth > 31
                    ? "Required fields are missing: [RecurrenceDayOfMonth]"
                    : null;
            case "RecursMonthlyNth":
                if (mask == null)
                {
                    return "Required fields are missing: [RecurrenceDayOfWeekMask]";
                }

                return string.IsNullOrWhiteSpace(instance) ? "Required fields are missing: [RecurrenceInstance]" : null;
            case "RecursYearly":
                if (dayOfMonth == null || dayOfMonth < 1 || dayOfMonth > 31)
                {
                    return "Required fields are missing: [RecurrenceDayOfMonth]";
                }

                return month == null ? "Required fields are missing: [RecurrenceMonthOfYear]" : null;
            case "RecursYearlyNth":
                if (mask == null)
                {
                    return "Required fields are missing: [RecurrenceDayOfWeekMask]";
                }

                if (string.IsNullOrWhiteSpace(instance))
                {
                    return "Required fields are missing: [RecurrenceInstance]";
                }

                return month == null ? "Required fields are missing: [RecurrenceMonthOfYear]" : null;
            default:
                return "RecurrenceType is invalid: " + type;
        }
    }

    public static void ApplyNextOccurrence(List<SObject> rows)
    {
        if (rows == null)
        {
            return;
        }

        var today = Date.today().toDateTime().Date;
        foreach (var row in rows)
        {
            if (row == null || !string.Equals(row.ApiName, "Holiday", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var source = row;
            if (row.Id != null)
            {
                try
                {
                    source = LocalDatabase.GetById(row.Id) ?? row;
                }
                catch (global::System.Exception)
                {
                    source = row;
                }
            }

            row.put("NextOccurrenceDate", NextOccurrence(source, today));
        }
    }

    private static Date NextOccurrence(SObject row, global::System.DateTime today)
    {
        if (!(row.get("IsRecurrence") is bool recurring) || !recurring)
        {
            return null;
        }

        var rule = RecurrenceRule.FromRow(row, AsDate(row.get("ActivityDate")));
        if (rule == null)
        {
            return null;
        }

        var cursor = today < rule.Start ? rule.Start : today;
        var limit = rule.End ?? cursor.AddDays(3660);
        while (cursor <= limit)
        {
            if (rule.Matches(cursor))
            {
                return new Date(cursor);
            }

            cursor = cursor.AddDays(1);
        }

        return null;
    }

    private static SObject MergeHoliday(SObject stored, SObject incoming)
    {
        if (stored == null)
        {
            return incoming;
        }

        var merged = new Holiday();
        foreach (var field in stored.getPopulatedFieldsAsMap())
        {
            merged.put(field.Key, field.Value);
        }

        foreach (var field in incoming.getPopulatedFieldsAsMap())
        {
            merged.put(field.Key, field.Value);
        }

        return merged;
    }

    private static bool? AsBool(object value) => value is bool flag ? flag : null;

    private static int? MonthNumber(string month) => RecurrenceRule.MonthOf(month);
}
