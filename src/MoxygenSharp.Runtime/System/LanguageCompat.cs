using System.Diagnostics;
using System.Reflection;
using System.Runtime.CompilerServices;
using Clr = global::System;

namespace Apex.System;

public partial class Exception
{
    private Exception _cause;
    internal Clr.Exception ClrSource;

    public Exception getCause()
    {
        if (_cause == null && InnerException != null)
        {
            _cause = InnerException as Exception ?? ApexExceptions.Map(InnerException);
        }

        return _cause;
    }

    public void initCause(Exception cause)
    {
        if (getCause() != null) throw new TypeException("Cause has already been set");
        _cause = cause;
    }

    public string getTypeName() => ApexExceptions.TypeName(GetType());
    public virtual string getStackTraceString() => FullTrace();
    public virtual int getLineNumber() => ApexExceptions.LineNumber(ClrSource ?? this);
}

public static class ApexExceptions
{
    public const string NullMessage = "Attempt to de-reference a null object";
    private static readonly ConditionalWeakTable<Clr.Exception, Exception> Mapped = new();

    public static bool Matches<T>(Clr.Exception error) where T : Exception
    {
        if (error is FinalException or UnexpectedException or AssertException or LimitException) return false;
        if (error is Exception) return error is T;
        if (error is Clr.OutOfMemoryException or Clr.StackOverflowException or Clr.Threading.ThreadAbortException) return false;
        if (Wide10MCompat.Modified(error) || Wide23CCompat.IsLoopError(error)) return false;
        var ns = error.GetType().Namespace ?? "";
        if (ns.StartsWith("NUnit", StringComparison.Ordinal)) return false;
        return Map(error) is T;
    }

    public static T As<T>(Clr.Exception error) where T : Exception { Wide13ATrace.Note(error); return (T)Map(error); }

    public static Exception Map(Clr.Exception error)
    {
        if (error is Exception apex) return apex;
        return Mapped.GetValue(error, Create);
    }

    private static Exception Create(Clr.Exception error)
    {
        var message = error.Message;
        Exception result = error switch
        {
            Clr.ArgumentOutOfRangeException { ParamName: "index", ActualValue: int at } => new ListException("List index out of bounds: " + at),
            Clr.IndexOutOfRangeException or Clr.ArgumentOutOfRangeException => new ListException(message),
            Clr.InvalidOperationException when Wide10MCompat.Modified(error) => new FinalException(Wide10MCompat.ModifiedMessage),
            Clr.InvalidOperationException when Wide23CCompat.IsLoopError(error) => new QueryException(message),
            Clr.DivideByZeroException => new MathException("Divide by 0"),
            Clr.OverflowException => new MathException(message),
            Clr.InvalidCastException => new TypeException(ApexText.CastMessage(global::System.Text.RegularExpressions.Regex.Replace(message, @"Apex\.System\.Apex(Integer|Long|Decimal|Double|Boolean)\b", "$1"), error)),
            Clr.InvalidOperationException when message == "Nullable object must have a value." => new NullPointerException(NullMessage),
            Clr.NullReferenceException => new NullPointerException(NullMessage),
            _ => new Exception(message)
        };
        result.ClrSource = error;
        return result;
    }

    internal static string QualifiedName(Clr.Type type)
    {
        var name = type.Name;
        for (var outer = type.DeclaringType; outer != null; outer = outer.DeclaringType)
        {
            name = outer.Name + "." + name;
        }

        return name;
    }

    internal static string TypeName(Clr.Type type)
    {
        if (type.Assembly == typeof(Exception).Assembly)
        {
            if (type == typeof(Cache.OrgCacheException)) return "cache.Org.OrgCacheException";
            if (type == typeof(Cache.SessionCacheException)) return "cache.Session.SessionCacheException";
            if (type.DeclaringType == typeof(EventBus)) return "eventbus." + type.Name;
            if (type.DeclaringType == typeof(Cache)) return "cache." + type.Name;
            if (type.DeclaringType == typeof(Compression)) return "compression." + type.Name;
            var ns = type.Namespace == "Apex.System" || string.IsNullOrEmpty(type.Namespace) ? "System" : type.Namespace;
            return ns + "." + QualifiedName(type);
        }

        return QualifiedName(type);
    }

    private static List<StackFrame> UserFrames(Clr.Exception error)
    {
        var frames = new List<StackFrame>();
        foreach (var frame in (ExceptionOrigin.Of(error) ?? new StackTrace(error, true)).GetFrames())
            if (frame.GetMethod() is { } m && UserFrame(m)) frames.Add(frame);
        Wide13ATrace.Extend(error, frames, UserFrame);
        Wide16ACompat.Fold(error, frames);
        return frames;
    }

    private static bool UserFrame(MethodBase method)
    {
        {
            var type = method.DeclaringType;
            if (type == null || Wide13ATrace.Hidden(method)) return false;
            var ns = type.Namespace ?? "";
            if (type.Assembly == typeof(Exception).Assembly || ns.StartsWith("System", StringComparison.Ordinal) ||
                ns.StartsWith("NUnit", StringComparison.Ordinal) || ns.StartsWith("MoxygenSharp", StringComparison.Ordinal) ||
                ns.StartsWith("Microsoft", StringComparison.Ordinal) || ns.StartsWith("InvokeStub", StringComparison.Ordinal))
            {
                return false;
            }

            return true;
        }
    }

    internal static string StackTrace(Clr.Exception error)
    {
        if (error.StackTrace == null && ExceptionOrigin.Of(error) == null) return "()";
        var frames = UserFrames(error);
        if (frames.Count == 0) return error.StackTrace ?? "()";
        var callbacks = Wide16ACompat.Callbacks(error, frames, UserFrame);
        return Wide13ATrace.Lead(error) + string.Join("\n", frames.Select((frame, at) =>
        {
            var method = frame.GetMethod();
            var type = method.DeclaringType;
            while (type.Name.StartsWith("<", StringComparison.Ordinal) && type.DeclaringType != null) type = type.DeclaringType;
            var name = method.Name == ".ctor" ? "<init>" : method.Name == ".cctor" ? "<clinit>" : Wide13ATrace.Name(method, method.Name);
            var lambda = Clr.Text.RegularExpressions.Regex.Match(name, "^<([^>]+)>");
            if (lambda.Success && method.Name != ".ctor" && method.Name != ".cctor") name = lambda.Groups[1].Value;
            name = Wide16ACompat.FrameName(name);
            return (callbacks?.Contains(at) == true ? "External entry point\n" : "") + "Class." + QualifiedName(type) + "." + name + ": line " + ExceptionOrigin.Line(frame) + ", column " + ExceptionOrigin.Column(frame);
        }));
    }

    internal static int LineNumber(Clr.Exception error)
    {
        if (error.StackTrace == null && ExceptionOrigin.Of(error) == null) return 0;
        var frame = UserFrames(error).FirstOrDefault();
        return frame == null ? 1 : ExceptionOrigin.Line(frame);
    }
}

public static class ApexReference
{
    // Keeps generated property backing fields out of JSON output.
    public sealed class TransientAttribute : Attribute { }

    // === compares references for objects and exact values for primitives.
    public static bool Same(object left, object right)
    {
        left = ApexBoxing.Unbox(left);
        right = ApexBoxing.Unbox(right);
        if (ReferenceEquals(left, right)) return !Wide10ACompat.Boxed(left);
        if (left == null || right == null || Wide10ACompat.ByReference(left, right)) return false;
        if (ApexCovariance.SameCollection(left, right)) return true;
        if (left is string || right is string || left is ID || right is ID)
        {
            return (left is string or ID) && (right is string or ID) && string.Equals(left.ToString(), right.ToString(), StringComparison.Ordinal);
        }

        if (IsNumber(left) && IsNumber(right)) return Apex.ApexSharp.Extensions.ApexEquals.Eq(left, right);
        if (left.GetType().IsValueType || left is Date or Datetime or Time) return left.Equals(right);
        return false;
    }

    public static bool Different(object left, object right) => !Same(left, right);

    private static bool IsNumber(object value) =>
        value is byte or sbyte or short or ushort or int or uint or long or ulong or float or double or decimal;
}

public static class ApexBatch
{
    public static List<TTo> Scope<TFrom, TTo>(List<TFrom> scope)
    {
        if (scope == null) return null;
        if (scope is List<TTo> same) return same;
        var result = new List<TTo>();
        foreach (var row in scope) result.add((TTo)ApexBoxing.Coerce(row, typeof(TTo)));
        return result;
    }
}

public static class ApexEnumMethods
{
    private static class Info<T> where T : struct, Enum
    {
        public static readonly (string Name, T Value)[] Members = Load();

        private static (string, T)[] Load()
        {
            var members = new List<(string, T)>();
            var seen = new HashSet<T>();
            foreach (var field in typeof(T).GetFields(BindingFlags.Public | BindingFlags.Static).OrderBy(f => f.MetadataToken))
            {
                var value = (T)field.GetValue(null);
                if (seen.Add(value)) members.Add((field.Name, value));
            }

            return members.ToArray();
        }
    }

    public static string name<T>(this T value) where T : struct, Enum
    {
        foreach (var member in Info<T>.Members)
        {
            if (member.Value.Equals(value)) return member.Name;
        }

        return value.ToString();
    }

    public static int ordinal<T>(this T value) where T : struct, Enum
    {
        var members = Info<T>.Members;
        for (var i = 0; i < members.Length; i++)
        {
            if (members[i].Value.Equals(value)) return i;
        }

        return Convert.ToInt32(value);
    }

    public static string name<T>(this T? value) where T : struct, Enum => value is { } v ? name(v) : throw new NullPointerException(ApexExceptions.NullMessage);
    public static int ordinal<T>(this T? value) where T : struct, Enum => value is { } v ? ordinal(v) : throw new NullPointerException(ApexExceptions.NullMessage);

    public static int compareTo<T>(this T? value, T? other) where T : struct, Enum => ordinal(value) - ordinal(other);
    public static bool equals<T>(this T? value, object other) where T : struct, Enum => Required(value).Equals(other);
    public static int hashCode<T>(this T? value) where T : struct, Enum => Required(value).GetHashCode();
    public static string ToString<T>(this T? value) where T : struct, Enum => Required(value).ToString();

    internal static T Required<T>(T? value) where T : struct, Enum => value ?? throw new NullPointerException(ApexExceptions.NullMessage);

    public static List<T> Values<T>() where T : struct, Enum => Wide22CLanguage.ReadOnly(new List<T>(Info<T>.Members.Select(m => m.Value)));
    public static List<T?> NullableValues<T>() where T : struct, Enum => Wide22CLanguage.ReadOnly(new List<T?>(Info<T>.Members.Select(m => (T?)m.Value)));

    public static T ValueOf<T>(string text) where T : struct, Enum
    {
        foreach (var member in Info<T>.Members)
        {
            if (string.Equals(member.Name, text, StringComparison.OrdinalIgnoreCase)) return member.Value;
        }

        throw new NoSuchElementException("No enum value found called " + text?.TrimStart());
    }
}
