using System.Diagnostics;
using System.Reflection;
using System.Runtime.CompilerServices;
using ClrError = global::System.Exception;
using G = global::System.Collections.Generic;

namespace Apex.System;

public partial class Exception
{
    private string FullTrace()
    {
        var trace = ApexExceptions.StackTrace(ClrSource ?? this);
        var linked = _cause != null || InnerException is Exception && FromUser;
        if (linked && getCause() is { } cause && !ReferenceEquals(cause, this) && cause.Depth(0) < 50)
            trace += "\nCaused by\n" + cause.FullTrace();
        return trace;
    }

    private int Depth(int n) => n > 50 || getCause() is not { } c ? n : c.Depth(n + 1);
}

internal static class Wide13ATrace
{
    private static readonly ConditionalWeakTable<ClrError, StackTrace> Caught = new();

    // .NET stops a trace at the catching frame; Apex reports the whole call stack.
    internal static void Note(ClrError error)
    {
        if (error == null || ExceptionOrigin.Of(error) != null || Caught.TryGetValue(error, out _)) return;
        Caught.AddOrUpdate(error, new StackTrace(0, true));
    }

    internal static bool Hidden(MethodBase m)
    {
        var t = m.DeclaringType;
        if (t?.Name == "Program" && t.Namespace == null && m.Name.Contains("Main")) return true;
        return m.IsPrivate && m.IsFinal && m.IsVirtual && m.Name.Contains('.');
    }

    internal static string Name(MethodBase m, string name)
    {
        if (m.IsSpecialName && (name.StartsWith("get_", StringComparison.Ordinal) || name.StartsWith("set_", StringComparison.Ordinal)))
            return "__sfdc_" + name[4..];
        return name;
    }

    internal static void Extend(ClrError error, G.List<StackFrame> frames, Func<MethodBase, bool> user)
    {
        if (frames.Count == 0 || !Caught.TryGetValue(error, out var outer)) return;
        var all = outer.GetFrames().Where(f => f.GetMethod() is { } m && user(m)).ToList();
        // Captured inside the catch handler: the catching frame is on both stacks.
        for (var k = global::System.Math.Min(frames.Count, all.Count); k > 0; k--)
        {
            var same = true;
            for (var j = 0; j < k && same; j++) same = frames[frames.Count - k + j].GetMethod() == all[j].GetMethod();
            if (!same) continue;
            frames.AddRange(all.Skip(k));
            return;
        }
    }

    internal static string Lead(ClrError error) => error is JSONException && ExceptionOrigin.Of(error) == null ? "(System Code)\n" : "";
}
