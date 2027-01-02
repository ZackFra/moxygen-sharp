using System.Diagnostics;
using System.Reflection;
using System.Runtime.CompilerServices;
using ClrType = global::System.Type;

namespace Apex.System;

public static partial class DataCompatRuntime
{
    private static HashSet<ID> emptied = new();
    private sealed record EmptiedState(HashSet<ID> Emptied, object Lookups);

    internal static bool InRecycleBin(ID id) => id != null && !emptied.Contains(id) && CorpusApiRuntime.IsDeleted(id);

    // Salesforce keeps emptied records readable through ALL ROWS until they are physically deleted.
    internal static void EmptyFromBin(ID id)
    {
        if (SetDeletedHandler == null) { CorpusApiRuntime.Purge(id); return; }
        emptied.Add(id);
    }

    private static List<Database.UndeleteResult> UndeleteFromBin(List<SObject> records, bool allOrNone)
    {
        if (emptied.Count == 0 || records == null || !records.Any(r => r?.Id != null && emptied.Contains(r.Id)))
            return LocalDatabase.UndeleteHandler(records, allOrNone);
        var results = new List<Database.UndeleteResult>();
        for (var i = 0; i < records.Count; i++)
        {
            var id = records[i]?.Id;
            if (id == null || !emptied.Contains(id)) { results.add(LocalDatabase.UndeleteHandler(new List<SObject> { records[i] }, allOrNone)[0]); continue; }
            if (allOrNone) throw new DmlException($"Undelete failed. First exception on row {i} with id {id}; first error: UNDELETE_FAILED, Entity is not in the recycle bin: []");
            var failed = new Database.UndeleteResult { id = id };
            failed.errors.add(new Database.Error { statusCode = "UNDELETE_FAILED", message = "Entity is not in the recycle bin" });
            results.add(failed);
        }
        return results;
    }
}

public partial class SObject
{
    // Apex compares records by type and populated field values.
    internal bool SameRecord(SObject other) => SameRecord(other, 0);

    private bool SameRecord(SObject other, int depth)
    {
        if (depth > 8) return true;
        if (ReferenceEquals(this, other)) return true;
        if (other == null || !string.Equals(ApiName, other.ApiName, StringComparison.OrdinalIgnoreCase)) return false;
        foreach (var pair in fields)
        {
            other.fields.TryGetValue(pair.Key, out var value);
            if (!SameValue(pair.Value, value)) return false;
        }
        foreach (var pair in other.fields)
            if (pair.Value != null && !fields.ContainsKey(pair.Key)) return false;
        foreach (var pair in parents)
        {
            other.parents.TryGetValue(pair.Key, out var parent);
            if (pair.Value == null ? parent != null : !pair.Value.SameRecord(parent, depth + 1)) return false;
        }
        foreach (var pair in other.parents)
            if (pair.Value != null && !parents.ContainsKey(pair.Key)) return false;
        foreach (var pair in children)
        {
            other.children.TryGetValue(pair.Key, out var rows);
            if ((pair.Value?.Count ?? 0) != (rows?.Count ?? 0)) return false;
            for (var i = 0; i < (pair.Value?.Count ?? 0); i++)
                if (pair.Value[i] == null ? rows[i] != null : !pair.Value[i].SameRecord(rows[i], depth + 1)) return false;
        }
        return other.children.All(p => children.ContainsKey(p.Key) || (p.Value?.Count ?? 0) == 0);
    }

    private static bool SameValue(object a, object b)
    {
        a = ApexBoxing.Unbox(a);
        b = ApexBoxing.Unbox(b);
        if (a == null || b == null) return a == null && b == null;
        if (a is string x && b is string y) return string.Equals(x, y, StringComparison.Ordinal);
        if (a is ID || b is ID) return a.Equals(b) || b.Equals(a);
        if (a is SObject r) return r.SameRecord(b as SObject);
        return Apex.ApexSharp.Extensions.ApexEquals.Eq(a, b) || a is Blob p && b is Blob q && p.bytes().SequenceEqual(q.bytes());
    }

    // Name, then the remaining standard fields, then custom fields, then Id.
    internal static int CompareRecords(SObject a, SObject b)
    {
        if (a == null || b == null) return a == null ? (b == null ? 0 : -1) : 1;
        if (ReferenceEquals(a, b)) return 0;
        var order = string.Compare(a.ApiName, b.ApiName, StringComparison.OrdinalIgnoreCase);
        if (order != 0) return order;
        static int Rank(string f) => f.Equals("Name", StringComparison.OrdinalIgnoreCase) ? 0 : f.Equals("Id", StringComparison.OrdinalIgnoreCase) ? 3 : f.EndsWith("__c", StringComparison.OrdinalIgnoreCase) ? 2 : 1;
        foreach (var name in a.fields.Keys.Union(b.fields.Keys, StringComparer.OrdinalIgnoreCase).OrderBy(Rank).ThenBy(f => f, StringComparer.OrdinalIgnoreCase))
        {
            a.fields.TryGetValue(name, out var x);
            b.fields.TryGetValue(name, out var y);
            if (SameValue(x, y)) continue;
            try { order = ApexValues.Compare(x, y); }
            catch (global::System.Exception e) when (e is ArgumentException or InvalidCastException or InvalidOperationException) { order = string.CompareOrdinal(Convert.ToString(x), Convert.ToString(y)); }
            if (order != 0) return order;
        }
        return 0;
    }

    internal void RequireField(string fieldName)
    {
        if (string.Equals(fieldName, "ChangeEventHeader", StringComparison.OrdinalIgnoreCase) && !fields.ContainsKey(fieldName) &&
            !ApiName.EndsWith("ChangeEvent", StringComparison.OrdinalIgnoreCase))
            throw new SObjectException($"Invalid field {fieldName} for {ApiName}");
    }

    internal void RequireOwnField(SObjectField field)
    {
        if (field == null) throw new NullPointerException("Argument cannot be null.");
        var describe = field.getDescribe();
        var owner = describe?.getSObjectType()?.ToString();
        if (owner == null || string.Equals(owner, ApiName, StringComparison.OrdinalIgnoreCase)) return;
        if (ApiName == "SObject" || !SchemaCatalog.Contains(ApiName)) return;
        if (owner == "Activity" && ApiName is "Task" or "Event") return;
        throw new SObjectException($"Invalid field {describe.getName()} for {ApiName}");
    }
}

// Apex records the stack of an exception when it is constructed.
internal static class ExceptionOrigin
{
    private static readonly ConditionalWeakTable<Exception, StackTrace> Origins = new();
    private static readonly ConditionalWeakTable<Assembly, object> Users = new();

    public static Func<StackFrame, int> LineOf { get; set; }

    internal static bool IsUser(Assembly a) => (bool)Users.GetValue(a, x =>
        x != typeof(Exception).Assembly && x.GetName().Name is var n && n != "MoxygenSharp.Moxygen" && n != "moxygen-sharp" &&
        x.GetReferencedAssemblies().Any(r => r.Name == typeof(Exception).Assembly.GetName().Name));

    public static void Capture(Exception error)
    {
        for (var skip = 2; skip < 8; skip++)
        {
            var method = new StackFrame(skip, false).GetMethod();
            if (method == null) return;
            var type = method.DeclaringType;
            if (type == null || typeof(global::System.Exception).IsAssignableFrom(type)) continue;
            if (IsUser(type.Assembly)) Origins.AddOrUpdate(error, new StackTrace(skip, true));
            return;
        }
    }

    public static StackTrace Of(global::System.Exception error) =>
        error is Exception e && Origins.TryGetValue(e, out var trace) ? trace : null;

    public static int Line(StackFrame frame) => global::System.Math.Max(1, Wide14BLines.Line(frame) is > 0 and var aligned ? aligned : LineOf?.Invoke(frame) is > 0 and var mapped ? mapped : frame.GetFileLineNumber());
    public static int Column(StackFrame frame) => LineOf != null || Wide14BLines.Line(frame) > 0 ? 1 : global::System.Math.Max(1, frame.GetFileColumnNumber());
}

public static class StackLines
{
    public static Func<StackFrame, int> Resolver { get => ExceptionOrigin.LineOf; set => ExceptionOrigin.LineOf = value; }
}

internal static class FormulaVisibility
{
    private static bool IsGlobal(MemberInfo m) => m.GetCustomAttributesData().Any(a => a.AttributeType.Name == "GlobalAttribute");

    public static void RequireGlobal(ClrType type)
    {
        if (type != null && ExceptionOrigin.IsUser(type.Assembly) && !IsGlobal(type)) throw new FormulaValidationException("context type must be global");
    }

    // FormulaEval only reads global members of global Apex classes.
    public static void Require(MemberInfo member, string path)
    {
        var owner = member.DeclaringType;
        if (owner == null || !ExceptionOrigin.IsUser(owner.Assembly)) return;
        if (!IsGlobal(owner) || !IsGlobal(member))
            throw new FormulaValidationException($"Field {path} does not exist. Check spelling.");
    }
}

public static partial class ApexCovariance
{
    internal static bool IsInstance(object value, ClrType target)
    {
        if (value is not IApexView || target.IsValueType || target.ContainsGenericParameters || !IsCollection(target)) return false;
        return (bool)typeof(ApexCovariance).GetMethod(nameof(Is)).MakeGenericMethod(target).Invoke(null, new[] { value });
    }
}

public sealed class MissingFlowAttribute : Attribute { }

public static partial class RelationshipAccess
{
    // Reading a field through a null relationship yields null in Apex.
    public static T Through<T>(SObject record, string relationship) where T : SObject =>
        Parent<T>(record, relationship) ?? Missing<T>();

    public static T Through<T>(T parent) where T : SObject => parent ?? Missing<T>();

    private static T Missing<T>() where T : SObject
    {
        var record = (T)Activator.CreateInstance(typeof(T));
        record.MissingParent = true;
        return record;
    }

    public static T MxThrough<T>(this SObject record, string relationship) where T : SObject => Through<T>(record, relationship);

    public static SObject Through(SObject parent) => parent ?? new SObject("SObject");
}

// Any collection is an Iterable<Object> in Apex.
public static class ApexIterable
{
    private sealed class View : Iterable<object>
    {
        private readonly object source;
        public View(object source) => this.source = source;
        public Iterator<object> iterator() => new(ApexCovariance.Enumerate(source).Cast<object>());
        public override string ToString() => source.ToString();
        public override bool Equals(object o) => source.Equals(IterableOrigin.Of(o));
        public override int GetHashCode() => source.GetHashCode();
    }

    private sealed class UserView : Iterable<object>
    {
        private readonly object source;
        public UserView(object source) => this.source = source;
        public Iterator<object> iterator() => ApexCovariance.UpIterator<object>(Invoke(source, "iterator"));
        public override string ToString() => source.ToString();
        public override bool Equals(object o) => source.Equals(IterableOrigin.Of(o));
        public override int GetHashCode() => source.GetHashCode();
    }

    private static global::System.Type Generic(object value, global::System.Type definition)
    {
        if (value == null) return null;
        for (var t = value.GetType(); t != null; t = t.BaseType)
            if (t.IsGenericType && t.GetGenericTypeDefinition() == definition) return t;
        return value.GetType().GetInterfaces().FirstOrDefault(t => t.IsGenericType && t.GetGenericTypeDefinition() == definition);
    }

    private static object Invoke(object value, string name)
    {
        try { return value.GetType().GetMethod(name, global::System.Type.EmptyTypes).Invoke(value, null); }
        catch (global::System.Reflection.TargetInvocationException e) when (e.InnerException != null)
        {
            global::System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(e.InnerException).Throw();
            throw;
        }
    }

    private static bool IsCollection(object value) => value is IApexCollection and global::System.Collections.IEnumerable and not global::System.Collections.IDictionary;

    // Every Iterator<T> is an Iterator<Object> in Apex.
    public static bool IsIterator(object value)
    {
        if (value == null) return false;
        if (Generic(value, typeof(Iterator<>)) != null) return true;
        var type = value.GetType();
        return type.Namespace is not ("System" or "Apex.System" or "Apex.SObjects") &&
            type.GetMethod("hasNext", global::System.Type.EmptyTypes) != null && type.GetMethod("next", global::System.Type.EmptyTypes) != null;
    }

    public static bool Is(object value) => value is Iterable<object> || IsCollection(value) || (value is not IApexCollection && Generic(value, typeof(Iterable<>)) != null);

    public static Iterable<object> Of(object value) => value == null ? null : value as Iterable<object> ?? (IsCollection(value) ? IterableOrigin.Track(new View(value), value) : Is(value) ? IterableOrigin.Track(new UserView(value), value) : (Iterable<object>)value);

    // Concatenating null with a string yields the text "null".
    public static string Concat(object value) => ApexInstanceOf.Text(value);
}
