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
        for (var offset = 0; offset < 14; offset++)
        {
            var day = local.Date.AddDays(offset);
            var window = Window(hours, (int)day.DayOfWeek);
            if (window.Closed)
            {
                continue;
            }

            if (window.AllDay)
            {
                var start = day;
                if (start > local)
                {
                    return start;
                }

                continue;
            }

            var open = day.Add(window.Start);
            if (open > local)
            {
                return open;
            }
        }

        return null;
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
        var time = local.TimeOfDay;
        var today = Window(hours, (int)local.DayOfWeek);
        if (today.AllDay)
        {
            return local.Date.AddDays(1);
        }

        if (!today.Closed && !today.Overnight && time >= today.Start && time < today.End)
        {
            return local.Date.Add(today.End);
        }

        if (!today.Closed && today.Overnight && time >= today.Start)
        {
            return local.Date.AddDays(1).Add(today.End);
        }

        var previous = Window(hours, ((int)local.DayOfWeek + 6) % 7);
        if (previous.Overnight && time < previous.End)
        {
            return local.Date.Add(previous.End);
        }

        return null;
    }

    private static global::System.DateTime? CurrentWindowStart(SObject hours, global::System.DateTime local)
    {
        var probe = local.AddMilliseconds(-1);
        var time = probe.TimeOfDay;
        var day = probe.Date;
        var today = Window(hours, (int)probe.DayOfWeek);
        if (today.AllDay)
        {
            return day;
        }

        if (!today.Closed && !today.Overnight && time >= today.Start && time < today.End)
        {
            return day.Add(today.Start);
        }

        if (!today.Closed && today.Overnight && time >= today.Start)
        {
            return day.Add(today.Start);
        }

        var previous = Window(hours, ((int)probe.DayOfWeek + 6) % 7);
        if (previous.Overnight && time < previous.End)
        {
            return day.AddDays(-1).Add(previous.Start);
        }

        return null;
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
}
