using System.Reflection;
using System.Text.RegularExpressions;
using DT = global::System.DateTime;

namespace Apex.System;

public class DuplicateMessageException : Exception
{
    public DuplicateMessageException() { }
    public DuplicateMessageException(string message) : base(message) { }
    public DuplicateMessageException(global::System.Exception inner) : base(inner) { }
    public DuplicateMessageException(string message, global::System.Exception inner) : base(message, inner) { }
}

public class QueueableDuplicateSignature
{
    internal readonly string Key;
    private QueueableDuplicateSignature(string key) { Key = key; }

    public static QueueableDuplicateSignatureBuilder Builder() => new();
    public static QueueableDuplicateSignatureBuilder builder() => Builder();

    public class QueueableDuplicateSignatureBuilder
    {
        private readonly StringBuilder parts = new();

        private QueueableDuplicateSignatureBuilder Add(char kind, string value)
        {
            parts.Append(kind).Append(value?.Length ?? -1).Append(':').Append(value);
            return this;
        }

        public QueueableDuplicateSignatureBuilder addId(ID value) => Add('i', value?.to15());
        public QueueableDuplicateSignatureBuilder addString(string value) => Add('s', value);
        public QueueableDuplicateSignatureBuilder addInteger(int? value) => Add('n', value?.ToString());
        public QueueableDuplicateSignature build() => new(parts.ToString());
    }
}

public partial class AsyncOptions
{
    public QueueableDuplicateSignature DuplicateSignature { get; set; }
}

internal static class AsyncCompat
{
    private static readonly Dictionary<string, ID> Signatures = new();

    internal static void Reset()
    {
        Signatures.Clear();
        Limits.ForgetTest();
    }

    // Salesforce returns the Id of a newly enqueued job in its 15 character form.
    internal static ID Enqueue(AsyncOptions options, Func<ID> enqueue)
    {
        var key = options?.DuplicateSignature?.Key;
        if (key != null && Signatures.TryGetValue(key, out var pending) &&
            AsyncRuntime.TrackedJobs.Any(j => j.Id == pending && j.Status == "Queued"))
        {
            throw new DuplicateMessageException("Attempt to enqueue job with duplicate queueable signature");
        }

        var id = enqueue();
        if (key != null) Signatures[key] = id;
        return id;
    }

    private static global::System.Type runningSchedule;

    internal static ID Schedule(string jobName, string cron, Schedulable job)
    {
        var next = CronSchedule.Next(cron, Datetime.now());
        if (jobName != null && AsyncRuntime.TrackedCronTriggers.Any(t => !t.Aborted && t.State == "WAITING" && string.Equals(t.JobName, jobName, StringComparison.OrdinalIgnoreCase)))
            throw new AsyncException("The Apex job named \"" + jobName + "\" is already scheduled for execution.");
        var triggerId = AsyncRuntime.BeginScheduled(AsyncRuntime.JobClassName(job), jobName, cron);
        if (next != null) AsyncRuntime.TrackedCronTriggers.Last().NextFireTime = next;
        var jobId = AsyncRuntime.TrackedJobs.Last().Id;
        Limits.recordQueueable();
        // A job that reschedules itself during a test leaves the next run waiting.
        var type = job?.GetType();
        if (type != null && type == runningSchedule && Test.Running) return triggerId;
        AsyncRuntime.Enqueue(jobId, () => AsyncRuntime.Run(AsyncJobKind.Scheduled, () =>
        {
            var outer = runningSchedule;
            runningSchedule = type;
            try { job.execute(new JobContext(jobId, triggerId)); }
            finally { runningSchedule = outer; }
        }));
        return triggerId;
    }

    internal static ID ScheduleBatch(object batch, string jobName, int minutesFromNow, int scope)
    {
        if (batch == null || jobName == null) throw new NullPointerException("Argument cannot be null.");
        if (minutesFromNow < 0) throw new AsyncException("minutesFromNow cannot be negative");
        var fire = Datetime.now().addMinutes(minutesFromNow);
        var t = UserClock.ToLocal(fire.toDateTime());
        var cron = $"{t.Second} {t.Minute} {t.Hour} {t.Day} {t.Month} ? {t.Year}";
        var triggerId = AsyncRuntime.BeginScheduled(AsyncRuntime.JobClassName(batch), jobName, cron);
        AsyncRuntime.TrackedCronTriggers.Last().NextFireTime = fire;
        var jobId = AsyncRuntime.TrackedJobs.Last().Id;
        // A batch scheduled from a job that Test.stopTest() is running stays queued.
        if (Test.Running && AsyncRuntime.Draining) return triggerId;
        AsyncRuntime.Enqueue(jobId, () => Database.executeBatch(batch, scope));
        return triggerId;
    }

    // ---------- Batch scopes ----------

    internal static global::System.Collections.Generic.List<object> BatchRows(object start)
    {
        var rows = new global::System.Collections.Generic.List<object>();
        if (start is Database.QueryLocator locator)
        {
            foreach (var row in locator.records()) rows.Add(row);
        }
        else if (start is IEnumerable raw and not string)
        {
            foreach (var row in raw) rows.Add(row);
        }
        else if (ApexCovariance.Enumerate(start) is { } walked)
        {
            foreach (var row in walked) rows.Add(row);
        }
        else if (start != null)
        {
            var iterable = start.GetType().GetInterfaces().FirstOrDefault(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(Iterable<>));
            var iterator = (iterable ?? start.GetType()).GetMethod("iterator", global::System.Type.EmptyTypes)?.Invoke(start, null);
            if (iterator != null)
            {
                var hasNext = iterator.GetType().GetMethod("hasNext");
                var next = iterator.GetType().GetMethod("next");
                while ((bool)hasNext.Invoke(iterator, null)) rows.Add(next.Invoke(iterator, null));
            }
        }

        return rows;
    }

    // Overloaded batch methods resolve to the one implementing Database.Batchable.
    internal static MethodInfo BatchMethod(object batch, string name)
    {
        var type = batch.GetType();
        var candidates = type.GetMethods().Where(m => m.Name == name).ToArray();
        if (candidates.Length <= 1) return candidates.FirstOrDefault();
        var contract = type.GetInterfaces().FirstOrDefault(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(Database.Batchable<>));
        if (contract != null)
        {
            var map = type.GetInterfaceMap(contract);
            for (var i = 0; i < map.InterfaceMethods.Length; i++)
                if (map.InterfaceMethods[i].Name == name) return map.TargetMethods[i];
        }
        return candidates.FirstOrDefault(m => m.GetParameters().FirstOrDefault()?.ParameterType == typeof(Database.BatchableContext)) ?? candidates[0];
    }

    internal static void RunChunks(object batch, object context, MethodInfo execute, global::System.Collections.Generic.List<object> rows, int size)
    {
        var scopeType = execute?.GetParameters().ElementAtOrDefault(1)?.ParameterType ?? typeof(List<SObject>);
        var itemType = scopeType.IsGenericType ? scopeType.GetGenericArguments()[0] : typeof(SObject);
        var records = typeof(SObject).IsAssignableFrom(itemType);
        if (records) rows = rows.Where(r => r is SObject).ToList();
        // Without Database.Stateful each transaction starts from the state left by start().
        var state = batch is Database.Stateful ? null : Snapshot(batch);
        for (var index = 0; index < rows.Count; index += size)
        {
            var chunk = (IList)Activator.CreateInstance(scopeType);
            for (var offset = index; offset < rows.Count && offset < index + size; offset++)
            {
                var item = rows[offset];
                if (item != null && !records && !itemType.IsInstanceOfType(item))
                {
                    if (ApexBoxing.Underlying(itemType) != null) item = ApexBoxing.Wrap(item, itemType);
                    var target = Nullable.GetUnderlyingType(itemType) ?? itemType;
                    if (item is IConvertible && typeof(IConvertible).IsAssignableFrom(target)) item = Convert.ChangeType(item, target);
                }

                chunk.Add(item);
            }

            Wide6BCompat.TrackBatch("EXECUTE", chunk);
            execute?.Invoke(batch, new[] { context, chunk });
            if (state != null) foreach (var (field, value) in state) field.SetValue(batch, Copy(value));
        }
    }

    private static (FieldInfo, object)[] Snapshot(object batch)
    {
        var fields = new global::System.Collections.Generic.List<(FieldInfo, object)>();
        for (var t = batch.GetType(); t != null && t.Assembly != typeof(AsyncCompat).Assembly && t != typeof(object); t = t.BaseType)
        {
            foreach (var f in t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                if (!f.IsInitOnly) fields.Add((f, Copy(f.GetValue(batch))));
        }

        return fields.ToArray();
    }

    private static object Copy(object value)
    {
        if (value is SObject record) return record.CopyRecord();
        var type = value?.GetType();
        if (type is { IsGenericType: true } && type.GetGenericTypeDefinition() is var d && (d == typeof(List<>) || d == typeof(Set<>) || d == typeof(Map<,>)))
            return type.GetMethod("clone", global::System.Type.EmptyTypes)?.Invoke(value, null) ?? value;
        return value;
    }
}

// Quartz cron expressions as accepted by System.schedule.
internal sealed class CronSchedule
{
    private static readonly string[] Months = "JAN FEB MAR APR MAY JUN JUL AUG SEP OCT NOV DEC".Split(' ');
    private static readonly string[] Days = "SUN MON TUE WED THU FRI SAT".Split(' ');
    private static readonly Regex Syntax = new(@"^[0-9A-Z*?,/#\-]+$", RegexOptions.IgnoreCase);

    private readonly string expression;
    private int[] seconds, minutes, hours;
    private HashSet<int> months, years;
    private Func<DT, bool> dayOfMonth, dayOfWeek;

    private CronSchedule(string expression) { this.expression = expression; }

    private StringException Invalid() => new("Invalid Cron Expression: " + expression);

    // Returns the next fire time, or null when the expression never fires again.
    internal static Datetime Next(string expression, Datetime after)
    {
        var schedule = new CronSchedule(expression);
        schedule.Parse();
        var local = schedule.Find(UserClock.ToLocal(after.toDateTime()));
        return local == null ? null : new Datetime(UserClock.ToUtc(local.Value));
    }

    private void Parse()
    {
        if (expression == null) throw new NullPointerException("Argument cannot be null.");
        var f = expression.ToUpperInvariant().Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
        if (f.Length is < 6 or > 7 || f.Any(p => !Syntax.IsMatch(p))) throw Invalid();
        seconds = Values(f[0], 0, 59).OrderBy(v => v).ToArray();
        minutes = Values(f[1], 0, 59).OrderBy(v => v).ToArray();
        hours = Values(f[2], 0, 23).OrderBy(v => v).ToArray();
        dayOfMonth = DayOfMonth(f[3]);
        months = Values(f[4], 1, 12, Months);
        dayOfWeek = DayOfWeek(f[5]);
        years = f.Length == 7 ? Values(f[6], 1970, 2299) : null;
    }

    private DT? Find(DT after)
    {
        var start = after.AddSeconds(1);
        var lastYear = years?.Max() ?? start.Year + 10;
        for (var day = start.Date; day.Year <= lastYear; day = day.AddDays(1))
        {
            if (years != null && !years.Contains(day.Year)) { day = new DT(day.Year, 12, 31); continue; }
            if (!months.Contains(day.Month)) { day = new DT(day.Year, day.Month, DT.DaysInMonth(day.Year, day.Month)); continue; }
            if (!dayOfMonth(day) || !dayOfWeek(day)) continue;
            foreach (var h in hours)
            {
                if (day == start.Date && h < start.Hour) continue;
                foreach (var m in minutes)
                {
                    if (day == start.Date && h == start.Hour && m < start.Minute) continue;
                    foreach (var s in seconds)
                    {
                        var at = day.AddHours(h).AddMinutes(m).AddSeconds(s);
                        if (at >= start) return at;
                    }
                }
            }
        }

        return null;
    }

    private int Number(string text, int min, int max, string[] names = null)
    {
        var named = names == null ? -1 : Array.IndexOf(names, text);
        if (named >= 0) return named + 1;
        if (!int.TryParse(text, out var value) || value < min || value > max) throw Invalid();
        return value;
    }

    private HashSet<int> Values(string field, int min, int max, string[] names = null)
    {
        var result = new HashSet<int>();
        foreach (var part in field.Split(','))
        {
            var slash = part.Split('/');
            if (slash.Length > 2) throw Invalid();
            var step = slash.Length == 2 ? Number(slash[1], 1, max) : 1;
            int from, to;
            if (slash[0] is "*" or "?") (from, to) = (min, max);
            else
            {
                var range = slash[0].Split('-');
                if (range.Length > 2) throw Invalid();
                from = Number(range[0], min, max, names);
                to = range.Length == 2 ? Number(range[1], min, max, names) : slash.Length == 2 ? max : from;
            }

            var span = max - min + 1;
            var count = to >= from ? to - from : to + span - from;
            for (var i = 0; i <= count; i += step) result.Add(min + ((from - min + i) % span));
        }

        return result;
    }

    private static int Last(DT d) => DT.DaysInMonth(d.Year, d.Month);

    private static int Weekday(DT d, int day)
    {
        var w = new DT(d.Year, d.Month, day).DayOfWeek;
        if (w == global::System.DayOfWeek.Saturday) return day == 1 ? 3 : day - 1;
        if (w == global::System.DayOfWeek.Sunday) return day == Last(d) ? day - 2 : day + 1;
        return day;
    }

    private Func<DT, bool> DayOfMonth(string field)
    {
        if (field is "*" or "?") return _ => true;
        if (field == "LW") return d => d.Day == Weekday(d, Last(d));
        var m = Regex.Match(field, @"^L(?:-(\d+))?$");
        if (m.Success)
        {
            var back = m.Groups[1].Success ? Number(m.Groups[1].Value, 0, 30) : 0;
            return d => d.Day == Last(d) - back;
        }

        m = Regex.Match(field, @"^(\d+)W$");
        if (m.Success)
        {
            var day = Number(m.Groups[1].Value, 1, 31);
            return d => day <= Last(d) && d.Day == Weekday(d, day);
        }

        var set = Values(field, 1, 31);
        return d => set.Contains(d.Day);
    }

    private Func<DT, bool> DayOfWeek(string field)
    {
        if (field is "*" or "?") return _ => true;
        if (field == "L") return d => d.DayOfWeek == global::System.DayOfWeek.Saturday;
        var m = Regex.Match(field, @"^(\w+)L$");
        if (m.Success)
        {
            var w = Number(m.Groups[1].Value, 1, 7, Days);
            return d => (int)d.DayOfWeek + 1 == w && d.Day + 7 > Last(d);
        }

        m = Regex.Match(field, @"^(\w+)#(\d)$");
        if (m.Success)
        {
            var w = Number(m.Groups[1].Value, 1, 7, Days);
            var nth = Number(m.Groups[2].Value, 1, 5);
            return d => (int)d.DayOfWeek + 1 == w && ((d.Day - 1) / 7) + 1 == nth;
        }

        var set = Values(field, 1, 7, Days);
        return d => set.Contains((int)d.DayOfWeek + 1);
    }
}

// Adapts an Apex class that extends another class and also implements Iterator.
public sealed class CustomIterator<T> : Iterator<T>
{
    private readonly Func<bool> more;
    private readonly Func<T> take;
    public CustomIterator(Func<bool> more, Func<T> take) { this.more = more; this.take = take; }
    public override bool hasNext() => more();
    public override T next() => take();
}
