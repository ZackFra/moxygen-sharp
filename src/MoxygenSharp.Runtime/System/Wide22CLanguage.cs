using ClrType = System.Type;

namespace Apex.System;

public static class Wide22CLanguage
{
    // Enum.values() hands back a list that cannot be changed.
    internal static List<T> ReadOnly<T>(List<T> list) { list.Fixed = true; return list; }

    public static string EnumText<T>(T? value) where T : struct, Enum =>
        Apex.ApexSharp.Extensions.ObjectExtensions.toString(ApexEnumMethods.Required(value));

    // A list of a subtype is an Iterable of the supertype.
    public static bool IsIterable<T>(object value)
    {
        if (value is Iterable<T>) return true;
        value = IterableOrigin.Of(value);
        if (value is Iterable<T>) return true;
        if (value is not IApexView view || value is not global::System.Collections.IList) return false;
        var root = ApexCovariance.RootOf(view);
        var wanted = typeof(List<>).MakeGenericType(typeof(T));
        return root.CollectionType == wanted || ApexCovariance.CanUpcast(root.CollectionType, wanted) || Widened(root.ElementType, typeof(T));
    }

    internal static bool Widened(ClrType from, ClrType to) =>
        from == typeof(Date) && to == typeof(Datetime) || from == typeof(AggregateResult) && to == typeof(SObject);

    internal static string CastName(ClrType t, string fallback) => t == typeof(SObjectType) || t == typeof(SObjectField) ? "Schema." + t.Name : fallback;
}

public partial class List<T> : IFixedList
{
    bool IFixedList.IsFixed => Fixed;
    internal bool Fixed;
    internal void Mutable()
    {
        if (Frozen || views?.Root is List<SObject> { Frozen: true } || Fixed || views != null && ApexCovariance.RootOf(this) is IFixedList { IsFixed: true }) throw new FinalException("Collection is read-only");
    }
}

internal interface IFixedList { bool IsFixed { get; } }
