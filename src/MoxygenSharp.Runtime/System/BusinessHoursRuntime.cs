using Apex.SObjects;

namespace Apex.System;

internal static class BusinessHoursRuntime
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
        if (target == null)
        {
            throw new NullPointerException();
        }

        var hours = Load(businessHoursId);
        RefreshHolidays();
        return IsOpen(hours, ToLocal(hours, target));
    }

    public static Datetime NextStartDate(ID businessHoursId, Datetime target)
    {
        if (target == null)
        {
            throw new NullPointerException();
        }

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
        if (startDate == null)
        {
            throw new NullPointerException();
        }

        var hours = Load(businessHoursId);
        var remaining = intervalMilliseconds / 60000L * 60000L;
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
        if (startDate == null || endDate == null)
        {
            throw new NullPointerException();
        }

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
            throw new MathException("null");
        }

        EnsureSeeded();
        var record = LocalDatabase.GetById(businessHoursId);
        if (record == null || !string.Equals(record.ApiName, "BusinessHours", StringComparison.OrdinalIgnoreCase))
        {
            throw new MathException("null");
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

        return !HolidayCloses(local);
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
            SubtractHolidays(intervals, day);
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

    private static void SubtractHolidays(List<OpenInterval> intervals, global::System.DateTime day)
    {
        foreach (var holiday in HolidayClosures())
        {
            if (!holiday.AppliesOn(day) && !holiday.AppliesOn(day.AddDays(1)) && !holiday.AppliesOn(day.AddDays(-1)))
            {
                continue;
            }

            var closed = holiday.Interval();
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

    private static bool HolidayCloses(global::System.DateTime local)
    {
        foreach (var holiday in HolidayClosures())
        {
            var closed = holiday.Interval();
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
                "SELECT Id, ActivityDate, IsAllDay, StartTimeInMinutes, EndTimeInMinutes, IsRecurrence FROM Holiday",
                new Map<string, object>()) ?? new List<SObject>();
        }
        catch (Exception)
        {
            return closures;
        }

        foreach (var row in rows)
        {
            // Recurrence expansion is not implemented; a recurring Holiday still
            // closes its stored ActivityDate when that date is present.
            var date = AsDate(row.get("ActivityDate"));
            if (date == null)
            {
                continue;
            }

            var startMinutes = AsInt(row.get("StartTimeInMinutes"));
            var endMinutes = AsInt(row.get("EndTimeInMinutes"));
            var allDay = row.get("IsAllDay") is bool allDayFlag
                ? allDayFlag
                : startMinutes == null || endMinutes == null;
            if (!allDay && (startMinutes == null || endMinutes == null || endMinutes <= startMinutes))
            {
                continue;
            }

            closures.Add(new HolidayClosure(date.Value, allDay, startMinutes ?? 0, endMinutes ?? 0));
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
        public HolidayClosure(global::System.DateTime date, bool allDay, int startMinutes, int endMinutes)
        {
            Date = date.Date;
            AllDay = allDay;
            StartMinutes = startMinutes;
            EndMinutes = endMinutes;
        }

        public global::System.DateTime Date { get; }
        public bool AllDay { get; }
        public int StartMinutes { get; }
        public int EndMinutes { get; }

        public bool AppliesOn(global::System.DateTime day) => day.Date == Date;

        public OpenInterval Interval()
        {
            if (AllDay)
            {
                return new OpenInterval(Date, Date.AddDays(1));
            }

            return new OpenInterval(Date.AddMinutes(StartMinutes), Date.AddMinutes(EndMinutes));
        }
    }
}
