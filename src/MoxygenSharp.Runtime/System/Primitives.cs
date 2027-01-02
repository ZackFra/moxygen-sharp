namespace Apex.System;

public static class Integer
{
    public static int valueOf(object value)
    {
        try
        {
            var raw = ApexBoxing.Unbox(value);
            if (raw is string text && WholeText(text) is { } whole) return int.Parse(whole);
            return Convert.ToInt32(raw);
        }
        catch (global::System.Exception ex) when (ex is FormatException or InvalidCastException or OverflowException)
        {
            throw new TypeException("Invalid integer: " + value);
        }
    }

    public static int valueOf(string value)
    {
        if (int.TryParse(value, out var parsed) || (WholeText(value) is { } whole && int.TryParse(whole, out parsed)))
        {
            return parsed;
        }

        throw new TypeException("Invalid integer: " + value);
    }

    // The org accepts an all-zero fraction such as "2.0".
    internal static string WholeText(string value)
    {
        var m = value == null ? null : global::System.Text.RegularExpressions.Regex.Match(value, @"^\s*([+-]?\d+)\.0+\s*$");
        return m is { Success: true } ? m.Groups[1].Value : null;
    }

    public static string format(int value) => value.ToString();
}

public static class Long
{
    public static long valueOf(object value) => DecimalMath.ParseNumber(() => Convert.ToInt64(ApexBoxing.Unbox(value) is string text ? Integer.WholeText(text) ?? text : ApexBoxing.Unbox(value)), "long", value);
}

public static class Double
{
    public static double valueOf(object value) => value is string text && Infinity(text) is { } inf ? inf : DecimalMath.ParseNumber(() => Convert.ToDouble(ApexBoxing.Unbox(value)), "double", value);
    public static double valueOf(string value) => Infinity(value) ?? DecimalMath.ParseNumber(() => double.Parse(value), "double", value);
    private static double? Infinity(string value) => value switch { "Infinity" or "+Infinity" => double.PositiveInfinity, "-Infinity" => double.NegativeInfinity, _ => null };
}

public static class Decimal
{
    public static decimal valueOf(object value) => DecimalMath.Parse(ApexBoxing.Unbox(value));
}

public static class Boolean
{
    public static bool valueOf(object value)
    {
        value = ApexBoxing.Unbox(value);
        if (value is bool b) return b;
        return bool.Parse(Convert.ToString(value));
    }
}

public static partial class String
{
    public static string valueOf(object value) => Convert.ToString(value);
    public static string valueOfGmt(Datetime value) => value?.GmtText();
    public static string valueOf(Date value) => value?.format();
    public static string format(string pattern, List<string> args) => MessageFormat.Format(pattern, args);

    public static bool isBlank(string value) => Wide13AText.Blank(value);
    public static bool isNotBlank(string value) => !isBlank(value);
    public static bool isEmpty(string value) => string.IsNullOrEmpty(value);
    public static string join(List<string> values, string separator) => global::System.String.Join(Wide13AText.Arg(separator), values ?? new List<string>());
    public static string join(Set<string> values, string separator) => join<string>(values, separator);
    public static string join(Iterable<string> values, string separator) => global::System.String.Join(Wide13AText.Arg(separator), values == null ? Enumerable.Empty<string>() : ApexCovariance.Enumerate(values).Cast<string>());
    public static string escapeSingleQuotes(string value) => value?.Replace("\\", "\\\\").Replace("'", "\\'");
    public static string format(string pattern, List<object> args) => MessageFormat.Format(pattern, args);
}

public static class StringExtensions
{
    public static string rightPad(this string value, int length) => (value ?? string.Empty).PadRight(length);
    public static string rightPad(this string value, int length, string pad) => MessageFormat.RightPad(value ?? string.Empty, length, Wide13AText.Arg(pad));
}

public static partial class Math
{
    public static int abs(int value) => value == int.MinValue ? value : global::System.Math.Abs(value);
    public static double abs(double value) => global::System.Math.Abs(value);
    public static decimal abs(decimal value) => global::System.Math.Abs(value);
    public static int max(int a, int b) => global::System.Math.Max(a, b);
    public static int min(int a, int b) => global::System.Math.Min(a, b);
    public static decimal max(decimal a, decimal b) => global::System.Math.Max(a, b);
    public static decimal min(decimal a, decimal b) => b < a ? b : a;
    public static decimal? max(decimal? a, decimal b) => a == null ? b : global::System.Math.Max(a.Value, b);
    public static decimal? min(decimal? a, decimal b) => a == null ? b : global::System.Math.Min(a.Value, b);
    public static decimal? max(decimal? a, decimal? b) => a == null ? b : b == null ? a : global::System.Math.Max(a.Value, b.Value);
    public static decimal? min(decimal? a, decimal? b) => a == null ? b : b == null ? a : global::System.Math.Min(a.Value, b.Value);
    public static double max(double a, double b) => global::System.Math.Max(a, b);
    public static double min(double a, double b) => global::System.Math.Min(a, b);
    public static double mod(double a, double b) => a % b;
    public static int mod(int a, int b) => Wide16ACompat.Mod(a, b);
    public static double floor(double value) => global::System.Math.Floor(value);
    public static decimal floor(decimal value) => global::System.Math.Floor(value);
    public static double ceil(double value) => global::System.Math.Ceiling(value);
    public static decimal ceil(decimal value) => global::System.Math.Ceiling(value);
    public static double round(double value) => DecimalMath.Round(value);
    public static int round(decimal value) => unchecked((int)DecimalMath.Round(value));
    public static double random() => global::System.Random.Shared.NextDouble();
    public static double sqrt(double value) => Wide19CCompat.Sqrt(value);
    public static double pow(double value, double exponent) => global::System.Math.Pow(value, exponent);
    public static int signum(int value) => global::System.Math.Sign(value);
    public static int signum(long value) => global::System.Math.Sign(value);
    public static int signum(double value) => global::System.Math.Sign(value);
    public static int signum(decimal value) => global::System.Math.Sign(value);
    public static double log(double value) => global::System.Math.Log(value);
    public static double log10(double value) => global::System.Math.Log10(value);
    public static double exp(double value) => global::System.Math.Exp(value);
    public static double cbrt(double value) => Wide8CCompat.Cbrt(value);
    public static double sin(double value) => global::System.Math.Sin(value);
    public static double cos(double value) => global::System.Math.Cos(value);
    public static double tan(double value) => global::System.Math.Tan(value);
    public static double asin(double value) => Wide19CCompat.Asin(value);
    public static double acos(double value) => Wide19CCompat.Acos(value);
    public static double atan(double value) => global::System.Math.Atan(value);
    public static double atan2(double y, double x) => global::System.Math.Atan2(y, x);
    public static long abs(long value) => value == long.MinValue ? value : global::System.Math.Abs(value);
    public static long max(long a, long b) => global::System.Math.Max(a, b);
    public static long min(long a, long b) => global::System.Math.Min(a, b);
}

public static partial class UserInfo
{
    public static ID getUserId() => SecurityRuntime.UserId;
    public static string getUserName() => SecurityRuntime.UserText("Username", "local@moxygen.sharp");
    public static string getName() => SecurityRuntime.UserName();
    public static ID getProfileId() => SecurityRuntime.ProfileId;
    public static string getLocale() => SecurityRuntime.UserText("LocaleSidKey", "en_US", "en_US");
    public static TimeZone getTimeZone() => TimeZone.getTimeZone(SecurityRuntime.IsAutomatedProcess ? DefaultTimeZone.Id : SecurityRuntime.UserText("TimeZoneSidKey", DefaultTimeZone.Id, DefaultTimeZone.Id));
    public static ID getOrganizationId() => ID.valueOf("00D000000000001");
    public static string getOrganizationName() => "Moxygen Sharp";
    public static string getFirstName() => SecurityRuntime.UserText("FirstName", "Local");
    public static string getLastName() => SecurityRuntime.UserText("LastName", "User");
    public static string getUserEmail() => SecurityRuntime.UserText("Email", "local@moxygen.sharp");
    public static string getLanguage() => SecurityRuntime.UserText("LanguageLocaleKey", "en_US", "en_US");
    public static string getDefaultCurrency() => "USD";
    public static string getSessionId() => SecurityRuntime.IsAutomatedProcess ? null : "local-session";
    public static bool isMultiCurrencyOrganization() => false;
    public static string getUserType() => SecurityRuntime.IsAutomatedProcess ? "AutomatedProcess" : "Standard";
    public static ID getUserRoleId() => SecurityRuntime.RoleId;
    public static bool isCurrentUserLicensed(string namespacePrefix) =>
        ProjectNamespace.Prefix != null || string.IsNullOrEmpty(namespacePrefix) ? true : throw new TypeException("Managed Package corresponding to namespace prefix not found");
    public static string getUiTheme() => "Theme4d";
    public static string getUiThemeDisplayed() => "Theme4d";
}

// Custom permission store for $Permission and FeatureManagement.checkPermission.
// A permission is true when Test.assignCustomPermission assigned the name, or when
// the current user has a PermissionSetAssignment whose permission set has a
// SetupEntityAccess row for that CustomPermission. Names match case-insensitively.
public static class CustomPermissionRuntime
{
    private static readonly Dictionary<string, (string Label, string Description)> Declared = new(StringComparer.OrdinalIgnoreCase);
    public static IReadOnlyDictionary<string, (string Label, string Description)> Declarations => Declared;
    public static void Declare(string name, string label, string description) => Declared[name] = (label, description);

    private static readonly HashSet<string> Assigned = new(StringComparer.OrdinalIgnoreCase);

    public static bool Has(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return false;
        }

        return Assigned.Contains(name) || HasAssignedThroughPermissionSet(name);
    }

    public static void Assign(string name)
    {
        if (!string.IsNullOrWhiteSpace(name))
        {
            Assigned.Add(name);
        }
    }

    public static void Reset() => Assigned.Clear();

    private static bool HasAssignedThroughPermissionSet(string name)
    {
        if (LocalDatabase.QueryHandler == null)
        {
            return false;
        }

        try
        {
            var permissionIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var permission in Query("SELECT Id, DeveloperName FROM CustomPermission"))
            {
                var developerName = permission.get("DeveloperName") as string;
                if (string.Equals(developerName, name, StringComparison.OrdinalIgnoreCase))
                {
                    var id = ReadId(permission, "Id");
                    if (id != null)
                    {
                        permissionIds.Add(id.to15());
                    }
                }
            }

            if (permissionIds.Count == 0)
            {
                return false;
            }

            var currentUserId = UserInfo.getUserId();
            var assignedPermissionSets = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var assignment in Query("SELECT AssigneeId, PermissionSetId FROM PermissionSetAssignment"))
            {
                var assigneeId = ReadId(assignment, "AssigneeId");
                var permissionSetId = ReadId(assignment, "PermissionSetId");
                if (assigneeId != null && permissionSetId != null && assigneeId == currentUserId)
                {
                    { assignedPermissionSets.Add(permissionSetId.to15()); CorpusApiRuntime.ExpandPermissionGroup(permissionSetId, assignedPermissionSets); }
                }
            }

            SecurityRuntime.AddProfileSet(assignedPermissionSets);
            if (assignedPermissionSets.Count == 0)
            {
                return false;
            }

            foreach (var access in Query("SELECT ParentId, SetupEntityId FROM SetupEntityAccess"))
            {
                var parentId = ReadId(access, "ParentId");
                var setupEntityId = ReadId(access, "SetupEntityId");
                if (parentId != null && setupEntityId != null
                    && assignedPermissionSets.Contains(parentId.to15())
                    && permissionIds.Contains(setupEntityId.to15()))
                {
                    return true;
                }
            }
        }
        catch (global::System.Exception)
        {
            return false;
        }

        return false;
    }

    private static List<SObject> Query(string query) =>
        LocalDatabase.QueryHandler(query, new Map<string, object>()) ?? new List<SObject>();

    private static ID ReadId(SObject record, string field)
    {
        var value = record?.get(field);
        if (value is ID id)
        {
            return id;
        }

        return value is string text && text.Length is 15 or 18 ? ID.valueOf(text) : null;
    }
}

public static partial class Test
{
    public static bool Running { get; set; } = true;
    public static HttpCalloutMock CalloutMock { get; set; }
    public static bool isRunningTest() => Running;
    public static void startTest() { Limits.EnterTest(); }
    public static void stopTest() { Limits.LeaveTest(); }
    public static void setCurrentPage(PageReference page) => ApexPages.CurrentPage = page ?? throw new NullPointerException("Null passed into Test.setCurrentPage()");
    public static void setCurrentPageReference(PageReference page) => setCurrentPage(page);
    public static void setCreatedDate(ID recordId, Datetime createdDate)
    {
        if (Limits.InTest) throw new NoAccessException("Use Test.setCreatedDate() only before Test.startTest().");
        if (recordId == null) throw new InvalidParameterValueException("Provide the ID of a test-context sObject as the first parameter for setCreatedDate().");
        if (createdDate == null) throw new InvalidParameterValueException("Provide a DateTime value as the second parameter for setCreatedDate().");
        if (LocalDatabase.GetByIdHandler != null && Gone(recordId))
            throw new NoDataFoundException("The sObject with the ID " + ID.valueOf(recordId.to15()) + " isn\u2019t part of this transaction. Provide the ID of an sObject that this test method created.");
        LocalDatabase.SetCreatedDateHandler?.Invoke(recordId, createdDate.WholeSecond());
    }
    public static List<ID> FixedSearchResults { get; set; }
    public static void setFixedSearchResults(List<ID> ids) => Fix(ids);
    public static void setFixedSearchResults(ID[] ids) { fixedSource = null; FixedSearchResults = Distinct(ids); }
    public static List<SObject> loadData(SObjectType type, string resourceName) => StaticDataLoader.Load(type, resourceName);
    public static ID getStandardPricebookId()
    {
        LocalDatabase.SeedStandardPricebookHandler?.Invoke();
        return ID.valueOf("01s000000000001");
    }
    public static object createStub(Type type, StubProvider provider) => StubFactory.Create(type?.clr(), provider);
    public static object createStub(global::System.Type type, StubProvider provider) => StubFactory.Create(type, provider);
    public static void setMock(Type interfaceType, object mock) => setMock(interfaceType?.clr(), mock);
    public static void setMock(global::System.Type interfaceType, object mock) => Wide15CCompat.SetMock(interfaceType, mock);

    public static void testInstall(InstallHandler handler, Version version) => testInstall(handler, version, false);
    public static void testInstall(InstallHandler handler, Version version, bool isPush)
    {
        Script(handler, "testInstall").onInstall(new LocalInstallContext(version, version != null, isPush));
    }

    // Local hook that grants a custom permission to the current user without
    // inserting SetupEntityAccess and PermissionSetAssignment rows.
    public static void assignCustomPermission(string name) => CustomPermissionRuntime.Assign(name);
}

public partial class Type
{
    private readonly global::System.Type clrType;
    private readonly string name;
    public Type(global::System.Type clrType, string name)
    {
        this.clrType = clrType;
        this.name = name;
    }

    private static readonly object TypeIndexGate = new();
    private static global::System.Collections.Generic.Dictionary<string, global::System.Type> typeIndex;
    private static int indexedAssemblies = -1;
    private static volatile bool assemblyLoaded = true;
    static Type() { AppDomain.CurrentDomain.AssemblyLoad += (_, _) => assemblyLoaded = true; }

    public static Type forName(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return null;
        var simple = name.Contains('.') ? name.Substring(name.LastIndexOf('.') + 1) : name;

        var index = TypeIndex();
        if (name.LastIndexOf('.') is > 0 and var dot && index.TryGetValue(name.Substring(name.LastIndexOf('.', dot - 1) + 1), out var nested))
        {
            return new Type(nested, nested.Name);
        }

        if (index.TryGetValue(simple, out var match))
        {
            if (!typeof(SObject).IsAssignableFrom(match) && SchemaCatalog.IsRegistered(simple) &&
                (match.Assembly == typeof(Type).Assembly ? (match.IsAbstract && match.IsSealed) || match == typeof(Location) || match == typeof(Address) : match.IsNested || name.StartsWith("Schema.", StringComparison.OrdinalIgnoreCase)))
            {
                var record = SchemaCatalog.NewSObject(simple);
                return new Type(record.GetType(), record.ApiName);
            }

            return new Type(match, match.Name);
        }

        var sobject = SchemaCatalog.NewSObject(simple);
        return new Type(sobject.GetType(), sobject.ApiName);
    }

    // Moxygen resolves a type for every queried row, so scan assemblies once
    // and rebuild only when another assembly has been loaded.
    private static global::System.Collections.Generic.Dictionary<string, global::System.Type> TypeIndex()
    {
        if (typeIndex != null && !assemblyLoaded) return typeIndex;
        assemblyLoaded = false;
        var assemblies = AppDomain.CurrentDomain.GetAssemblies();
        lock (TypeIndexGate)
        {
            if (typeIndex != null && indexedAssemblies == assemblies.Length)
            {
                return typeIndex;
            }

            var index = new global::System.Collections.Generic.Dictionary<string, global::System.Type>(StringComparer.OrdinalIgnoreCase);
            var records = new global::System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var assembly in assemblies)
            {
                global::System.Type[] types;
                try
                {
                    types = assembly.GetTypes();
                }
                catch
                {
                    continue;
                }

                foreach (var match in types)
                {
                    var typeName = match.Name;
                    if (match.IsNested && match.Namespace is { } outer && !outer.StartsWith("System", StringComparison.Ordinal) && !outer.StartsWith("MS.", StringComparison.Ordinal))
                    {
                        index.TryAdd(match.DeclaringType.Name + "." + typeName, match);
                    }

                    if (records.Contains(typeName))
                    {
                        continue;
                    }

                    if (typeof(SObject).IsAssignableFrom(match) && match != typeof(SObject))
                    {
                        index[typeName] = match;
                        records.Add(typeName);
                        continue;
                    }

                    var ns = match.Namespace;
                    if (ns != null && !index.ContainsKey(typeName) &&
                        !ns.StartsWith("System", StringComparison.Ordinal) &&
                        !ns.StartsWith("MS.", StringComparison.Ordinal))
                    {
                        index[typeName] = match;
                    }
                }
            }

            typeIndex = index;
            indexedAssemblies = assemblies.Length;
            return typeIndex;
        }
    }

    public object newInstance()
    {
        if (Wide16CInstance(out var made)) return made;
        if (typeof(SObject).IsAssignableFrom(clrType))
        {
            return SchemaCatalog.NewSObject(name);
        }

        return Wide10ACompat.Mark(Construct());
    }

    public string getName() => name;

    public string MxName() => getName();
    public global::System.Type clr() => clrType;
    public static implicit operator Type(global::System.Type type) => type == null ? null : new Type(type, LiteralName(ApexBoxing.Clr(type))).ForUser();
    public override bool Equals(object obj)
    {
        if (obj is Type other) return clrType == other.clrType || (clrType != null && other.clrType != null && ApexBoxing.Clr(clrType) == ApexBoxing.Clr(other.clrType)) || string.Equals(name, other.name, StringComparison.OrdinalIgnoreCase);
        if (obj is global::System.Type clr) return clrType == clr;
        return false;
    }
    public override int GetHashCode() => clrType?.GetHashCode() ?? 0;
    public static bool operator ==(Type left, Type right) => Equals(left, right);
    public static bool operator !=(Type left, Type right) => !Equals(left, right);
    public static bool operator ==(Type left, global::System.Type right) => left?.clrType == right;
    public static bool operator !=(Type left, global::System.Type right) => left?.clrType != right;
}

public partial class System
{
    public enum AccessLevel { USER_MODE, SYSTEM_MODE }

    public static ID schedule(string jobName, string cron, Schedulable job) => AsyncCompat.Schedule(jobName, cron, job ?? throw new NullPointerException("schedulable object cannot be null"));

    public static void abortJob(string jobId) => Wide9MCompat.Abort(jobId);

    public static ID enqueueJob(Queueable job) => EnqueueChained(job, null);
    public static ID enqueueJob(Queueable job, int delayMinutes) => EnqueueChained(job, delayMinutes);
    private static ID EnqueueChained(Queueable job, int? delayMinutes)
    {
        if (job == null) throw new NullPointerException("Argument cannot be null.");
        QueueableState.Check(job);
        var chain = CorpusApiRuntime.Chain(delayMinutes);
        Wide12CCompat.CheckQueueableLimit();
        var jobId = AsyncRuntime.BeginJob(AsyncJobKind.Queueable, AsyncRuntime.JobClassName(job), null);
        CorpusApiRuntime.Remember(jobId, chain);
        Limits.RecordEnqueued();
        // A queueable submitted by a scheduled job during Test.stopTest() stays queued.
        if (Test.Running && AsyncRuntime.Draining && AsyncRuntime.IsScheduled) return jobId.AsShort();
        job = JobCopy.Of(job);
        AsyncRuntime.Enqueue(jobId, () => AsyncRuntime.Run(AsyncJobKind.Queueable, () => CorpusApiRuntime.RunQueueable(job, jobId)));
        return jobId.AsShort();
    }

    public static bool isBatch() => AsyncRuntime.IsBatch;
    public static bool isFuture() => AsyncRuntime.IsFuture;
    public static bool isQueueable() => AsyncRuntime.IsQueueable && !CorpusApiRuntime.InFinalizer;
    public static bool isScheduled() => AsyncRuntime.IsScheduled;

    public static ID scheduleBatch(object batch, string jobName, int minutesFromNow) => scheduleBatch(batch, jobName, minutesFromNow, 200);
    public static ID scheduleBatch(object batch, string jobName, int minutesFromNow, int scope) => AsyncCompat.ScheduleBatch(Wide6BCompat.Unwrap(batch), jobName, minutesFromNow, scope);

    public static long currentTimeMillis() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
    public static int hashCode(object value) => Wide9MCompat.Hash(Wide9MCompat.Arg(ApexBoxing.Unbox(value), 1));
    public static bool equals(object left, object right) => ApexStdlib.Eq(Wide9MCompat.Arg(left, 1), right);
    public static PageReference currentPageReference() => ApexPages.currentPage();

    public static void debug(object value) => Console.WriteLine(value);
    public static void debug(LoggingLevel level, object value) => Console.WriteLine(value);
    public static Datetime now() => Datetime.now();
    public static Date today() => Date.today();
    public static void assert(bool condition) { if (!condition) throw Wide9MCompat.Failed(); }
    public static void assert(bool condition, object message) { if (!condition) throw Wide9MCompat.Failed(message == null ? null : Wide9MCompat.Text(message)); }
    public static void assertEquals(object expected, object actual) => ApexAssert.areEqual(expected, actual);
    public static void assertEquals(object expected, object actual, object message) => ApexAssert.areEqual(expected, actual, message);
    public static void assertNotEquals(object expected, object actual) => ApexAssert.areNotEqual(expected, actual);
    public static IDisposable runAs(Version version) => SecurityRuntime.RunAsVersion(version);
    [global::System.Runtime.CompilerServices.OverloadResolutionPriority(1)] public static IDisposable runAs(SObject user) => SecurityRuntime.RunAs(user);
}

public enum LoggingLevel { NONE, INTERNAL, FINEST, FINER, FINE, DEBUG, INFO, WARN, ERROR }


public static partial class Assert
{
    public static void areEqual(object expected, object actual) => ApexAssert.areEqual(expected, actual);
    public static void areEqual(object expected, object actual, string message) => ApexAssert.areEqual(expected, actual, message);
    public static void areNotEqual(object expected, object actual) => ApexAssert.areNotEqual(expected, actual);
    public static void areNotEqual(object expected, object actual, string message) => ApexAssert.areNotEqual(expected, actual, message);
    public static void fail() => throw Wide9MCompat.Failed("Assertion failed");
    public static void fail(string message) => throw Wide9MCompat.Suffixed("Assertion failed", Wide9MCompat.Message(message));
    public static void isTrue(bool condition) => System.assert(condition);
    public static void isTrue(bool condition, string message) => System.assert(condition, Wide9MCompat.Message(message));
    public static void isFalse(bool condition) => System.assert(!condition);
    public static void isFalse(bool condition, string message) => System.assert(!condition, Wide9MCompat.Message(message));
    public static void isNull(object value) => Wide9MCompat.Check(value == null, "Nullable object asserted with non null value", null);
    public static void isNotNull(object value) => Wide9MCompat.Check(value != null, "Instance expected to be a non null value", null);
    public static void isNotNull(object value, string message) => Wide9MCompat.Check(value != null, "Instance expected to be a non null value", Wide9MCompat.Message(message));
    public static void isNull(object value, string message) => Wide9MCompat.Check(value == null, "Nullable object asserted with non null value", Wide9MCompat.Message(message));

}
