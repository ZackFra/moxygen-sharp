using System.Collections.Concurrent;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using ClrType = global::System.Type;
using G = global::System.Collections.Generic;

namespace Apex.System;

public static partial class Wide15ACompat
{
    // ---------- construction ----------

    public sealed class Hook
    {
        internal ClrType Root, Next;
        internal object Shadow;
        internal readonly G.List<ClrType> Done = new();
        internal Hook Outer;
    }

    [ThreadStatic] private static Hook pending;
    private const BindingFlags Own = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly;
    private static readonly ConcurrentDictionary<ClrType, MethodInfo> Pre = new();
    private static readonly ConcurrentDictionary<ClrType, FieldInfo[]> Fields = new();
    private static readonly ConcurrentDictionary<ClrType, ClrType> Concrete = new();

    private static MethodInfo PreOf(ClrType t) =>
        Pre.GetOrAdd(t, x => x.GetMethod("moxygenPreInit", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly, null, ClrType.EmptyTypes, null));

    private static void Run(object o, ClrType t)
    {
        var m = PreOf(t);
        if (m == null) return;
        try { m.Invoke(o, null); }
        catch (TargetInvocationException e) when (e.InnerException != null) { ExceptionDispatchInfo.Capture(e.InnerException).Throw(); }
    }

    private static ClrType Shape(ClrType t) => !t.IsAbstract ? t : Concrete.GetOrAdd(t, x =>
    {
        ClrType[] types;
        try { types = x.Assembly.GetTypes(); }
        catch (ReflectionTypeLoadException e) { types = e.Types.Where(y => y != null).ToArray(); }
        return types.FirstOrDefault(y => y.IsClass && !y.IsAbstract && !y.ContainsGenericParameters && x.IsAssignableFrom(y) && !y.Name.Contains("Stub"));
    });

    // Runs the initializers from `type` up to `stop` before super(...) arguments are evaluated.
    public static Hook Start(ClrType type, ClrType stop, ClrType root, ClrType next)
    {
        var h = pending;
        if (h == null || h.Root != root || h.Next != type)
        {
            h = new Hook { Root = root, Outer = pending };
            var shape = Shape(type);
            if (shape != null) h.Shadow = RuntimeHelpers.GetUninitializedObject(shape);
        }
        pending = h.Outer;
        h.Next = null;
        if (h.Shadow != null)
            for (var t = type; t != null && t != stop && t != root; t = t.BaseType)
            {
                if (h.Done.Contains(t)) continue;
                Run(h.Shadow, t);
                h.Done.Add(t);
            }
        h.Next = next;
        pending = h;
        return h;
    }

    public static T First<T>(Hook h, Func<T> value) => Then(value);

    public static T Then<T>(Func<T> value)
    {
        var h = pending;
        try { return value(); }
        catch { pending = h?.Outer; throw; }
    }

    public static void PreInit(object instance, ClrType root)
    {
        var h = pending;
        if (h == null || h.Root != root || h.Next != root || !h.Done.All(t => t.IsInstanceOfType(instance)))
        {
            Wide13ACompat.PreInit(instance, root);
            return;
        }
        pending = h.Outer;
        foreach (var t in h.Done)
            foreach (var f in Fields.GetOrAdd(t, x => x.GetFields(Own)))
                f.SetValue(instance, f.GetValue(h.Shadow));
        for (var t = instance.GetType(); t != null && t != root && t != typeof(object); t = t.BaseType)
            if (!h.Done.Contains(t)) Run(instance, t);
    }
}
