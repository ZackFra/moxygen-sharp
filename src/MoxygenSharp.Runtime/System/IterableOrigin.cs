using System.Runtime.CompilerServices;

namespace Apex.System;

// A widened Iterable stands in for the collection it came from, so type tests and casts see that collection.
public static class IterableOrigin
{
    private static readonly ConditionalWeakTable<object, object> Copies = new();
    private static volatile bool any;

    internal static T Track<T>(T view, object source) where T : class
    {
        Copies.AddOrUpdate(view, source);
        any = true;
        return view;
    }

    public static object Of(object value) => any && value != null && Copies.TryGetValue(value, out var source) ? source : value;

    public static bool Is<T>(object value) where T : class => value is T || Of(value) is T || Wide8BCompat.IsRecordView<T>(value) || Wide11ACompat.IsRecordList(value, typeof(T));

    // A copy that already satisfies the cast keeps working as before.
    public static T Down<T>(object value) where T : class => value is T same ? same : Of(value) is IApexView ? Wide5AObject.Down<T>(value) : (T)Wide8BCompat.RecordView<T>(Of(value));
}
