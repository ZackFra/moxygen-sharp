using System.Diagnostics;
using System.Reflection;
using System.Runtime.CompilerServices;
using ClrError = global::System.Exception;
using ClrType = global::System.Type;
using G = global::System.Collections.Generic;

namespace Apex.System;

// Language semantics observed on a Salesforce org.
public static class Wide16ACompat
{
    // Marks a break that leaves the loop around a switch; the transpiler replaces it.
    public static void LeaveLoop() { }

    // ---------- operators ----------

    // Integer and Long division wrap where .NET throws.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int Div(int a, int b) => b == -1 ? unchecked(-a) : a / b;
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static long Div(long a, long b) => b == -1 ? unchecked(-a) : a / b;
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int Mod(int a, int b) => b == -1 ? 0 : a % b;
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static long Mod(long a, long b) => b == -1 ? 0 : a % b;

    // A null Boolean used as a condition throws, also when it comes from safe navigation.
    public static bool Cond(bool? value) => value ?? throw ApexBoxing.Npe();
    public static bool Cond(bool value) => value;
    public static bool Cond(ApexBoolean value) => ApexBoolean.V(value);

    // Compound assignment and ++/-- on a null numeric field throw.
    public static T Need<T>(T? value) where T : struct => value ?? throw ApexBoxing.Npe();
    public static int Need(ApexInteger value) => ApexInteger.V(value);
    public static long Need(ApexLong value) => ApexLong.V(value);
    public static decimal Need(ApexDecimal value) => ApexDecimal.V(value);
    public static double Need(ApexDouble value) => ApexDouble.V(value);

    // ---------- casts ----------

    private static TypeException BadCast(object value, string to) =>
        new("Invalid conversion from runtime type " + CastSource(value) + " to " + to);

    private static string CastSource(object value) => value is Enum ? TypeName(value.GetType()) : Apex.ApexSharp.Extensions.ApexCast.RuntimeTypeName(value);

    internal static string TypeName(ClrType t)
    {
        t = Nullable.GetUnderlyingType(t) ?? t;
        if (t.Assembly == typeof(Wide16ACompat).Assembly && Qualified(t)) return ApexExceptions.TypeName(t);
        return ApexExceptions.QualifiedName(t);
    }

    private static bool Qualified(ClrType t) => t.Namespace == "Apex.System" && (t == typeof(Type) || t != typeof(Exception) && typeof(Exception).IsAssignableFrom(t) || t.IsEnum && t.DeclaringType == null);

    internal static string CastName(ClrType t, string fallback) => Qualified(t) ? ApexExceptions.TypeName(t) : Wide22CLanguage.CastName(t, fallback);

    internal static string CastName(string clr, string fallback)
    {
        if (!clr.StartsWith("Apex.System.", StringComparison.Ordinal)) return fallback;
        var t = typeof(Wide16ACompat).Assembly.GetType(clr);
        return t == null ? fallback : CastName(t, fallback);
    }

    internal static string Unnullable(string clr) =>
        clr.StartsWith("System.Nullable`1[", StringComparison.Ordinal) && clr.EndsWith(']') ? clr[18..^1] : clr;

    private static void CheckCast(object value, string to)
    {
        if (ApexBoxing.Unbox(value) is (string or bool or Enum) and var v) throw BadCast(v, to);
    }

    public static ApexInteger CastInteger(object value) { CheckCast(value, "Integer"); return OrgCCompat.CastInteger(value); }
    public static ApexLong CastLong(object value) { CheckCast(value, "Long"); return OrgCCompat.CastLong(value); }
    public static ApexDecimal CastDecimal(object value) { CheckCast(value, "Decimal"); return ApexBoxing.ToDecimal(value); }
    public static decimal? UnboxDecimal(object value) { CheckCast(value, "Decimal"); return Apex.ApexSharp.Extensions.ApexUnbox.ToDecimal(value); }
    public static ApexDouble CastDouble(object value) { CheckCast(value, "Double"); return ApexBoxing.ToDouble(value); }

    // ---------- collections ----------

    internal static InvalidOperationException Modified() => new("Collection was modified; enumeration operation may not execute.");

    internal sealed class RecordComparer<T> : IEqualityComparer<T>
    {
        public static readonly RecordComparer<T> Instance = new();
        public bool Equals(T x, T y) => ReferenceEquals(x, y) || x is SObject a && a.SameRecord(y as SObject);
        public int GetHashCode(T obj) => obj is SObject r ? r.KeyHash() : 0;
    }

    internal static IEqualityComparer<T> ComparerFor<T>()
    {
        if (typeof(T) != typeof(SObject) && typeof(SObject).IsAssignableFrom(typeof(T))) return RecordComparer<T>.Instance;
        if (typeof(T) == typeof(ApexDecimal)) return Wide22CCompat.ComparerFor<T>();
        return null;
    }

    // ---------- stack traces ----------

    private static readonly ConditionalWeakTable<ClrError, object> Reflected = new();

    internal static void FromNewInstance(ClrError error) => Reflected.AddOrUpdate(error, Reflected);

    private static bool InitHelper(string name) =>
        name.StartsWith("moxygenInstanceInit", StringComparison.Ordinal) || name is "moxygenPreInit" or "moxygenCtorInit";

    internal static string FrameName(string name) => InitHelper(name) ? "<init>" : name;

    private static bool IsCtor(string name) => name == ".ctor" || InitHelper(name);

    // Folds generated helper frames into the Apex frame they belong to.
    internal static void Fold(ClrError error, G.List<StackFrame> frames)
    {
        for (var i = 0; i + 1 < frames.Count; i++)
        {
            MethodBase a = frames[i].GetMethod(), b = frames[i + 1].GetMethod();
            if (b.Name == "ToString" && string.Equals(a.Name, "toString", StringComparison.OrdinalIgnoreCase)) { frames.RemoveAt(i + 1); i--; }
            else if (InitHelper(a.Name) && IsCtor(b.Name) && a.DeclaringType == b.DeclaringType) { frames.RemoveAt(i + 1); i--; }
        }
        // An exception thrown while Type.newInstance() builds the object starts at the caller.
        if (frames.Count > 1 && Reflected.TryGetValue(error, out _) && IsCtor(frames[0].GetMethod().Name)) frames.RemoveAt(0);
    }

    // Frames of the callbacks that collections invoke through the platform.
    internal static G.HashSet<int> Callbacks(ClrError error, G.List<StackFrame> frames, Func<MethodBase, bool> user)
    {
        if (!frames.Any(f => f.GetMethod().Name is "compare" or "equals" or "hashCode")) return null;
        var all = (ExceptionOrigin.Of(error) ?? new StackTrace(error, true)).GetFrames();
        G.HashSet<int> marks = null;
        var k = 0;
        var inside = false;
        foreach (var f in all)
        {
            if (k >= frames.Count) break;
            var m = f.GetMethod();
            if (m == null) continue;
            if (!user(m))
            {
                var t = m.DeclaringType;
                while (t?.DeclaringType != null) t = t.DeclaringType;
                if (t?.Assembly == typeof(Wide16ACompat).Assembly && t.Name is "ApexValues" or "List`1" or "Set`1" or "Map`2" or "ApexStdlib") inside = true;
                continue;
            }
            if (frames[k].GetMethod() != m) break;
            if (inside && k > 0 && frames[k - 1].GetMethod().Name is "compare" or "equals" or "hashCode") (marks ??= new()).Add(k);
            inside = false;
            k++;
        }
        return marks;
    }
}

public partial class Exception
{
    internal string StoredMessage() => _nullMessage ? null : _apexMessage == null && InnerException is null or Exception && base.Message.StartsWith("Exception of type '", StringComparison.Ordinal) ? "Script-thrown exception" : Message;
}

public partial class SObject
{
    // Only fields whose equality is exact take part, so equal records always share a hash.
    internal int KeyHash()
    {
        var hash = StringComparer.OrdinalIgnoreCase.GetHashCode(ApiName ?? "");
        foreach (var name in KeyFields)
        {
            if (!fields.TryGetValue(name, out var v) || v == null) continue;
            v = ApexBoxing.Unbox(v);
            var text = v switch { string s => s, ID id => id.ToString(), _ => null };
            if (text == null) continue;
            hash = unchecked(hash * 31 + (text.Length is 15 or 18 ? text.Substring(0, 15) : text).ToLowerInvariant().GetHashCode());
        }
        return hash;
    }

    private static readonly string[] KeyFields = { "Id", "Name", "LastName" };
}

public partial class List<T>
{
    internal int Changes;

    internal void Changed() => Changes++;

    public Iterator<T> CheckedIterator() => new(Wide21CCompat.Live(this)) { Check = Watch() };

    private Action Watch()
    {
        int count = Count, seen = Changes;
        return () => { if (Count != count || Changes != seen) throw Wide16ACompat.Modified(); };
    }
}

public partial class Set<T>
{
    public Iterator<T> CheckedIterator()
    {
        if (Owner != null) return KeyIterator();
        var seen = version;
        return new Iterator<T>(this) { Check = () => { if (seen != version) throw Wide16ACompat.Modified(); } };
    }

    public struct SetWalk : IEnumerator<T>
    {
        private readonly Set<T> set;
        private readonly int seen;
        private HashSet<T>.Enumerator inner;
        private readonly IEnumerator<T> keys;
        internal SetWalk(Set<T> set)
        {
            this.set = set; seen = set.version;
            if (set.Owner == null) { inner = ((HashSet<T>)set).GetEnumerator(); keys = null; }
            else { inner = default; keys = set.Walk(); }
        }
        public bool MoveNext()
        {
            if (keys != null) return keys.MoveNext();
            if (seen != set.version) throw Wide16ACompat.Modified();
            return inner.MoveNext();
        }
        public T Current => keys != null ? keys.Current : inner.Current;
        object global::System.Collections.IEnumerator.Current => Current;
        public void Reset() => throw new NotSupportedException();
        public void Dispose() { if (keys != null) keys.Dispose(); else inner.Dispose(); }
    }
}

public partial class Iterator<T>
{
    internal Action Check;
}
