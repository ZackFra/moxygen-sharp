using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace Apex.System;

internal static partial class Wide16BSoql
{
    private static readonly ConditionalWeakTable<object, string> W23BDeclared = new();
    private static readonly Regex W23BAnyAggCall = new(@"(?<![\w.:])(COUNT|COUNT_DISTINCT|SUM|AVG|MIN|MAX)\s*\(\s*([A-Za-z_][\w.]*)\s*\)", I);

    // Unboxing drops the element type of a bound collection, which an empty one still has to honour.
    internal static object W23BUnboxBind(object value)
    {
        var plain = ApexBoxing.UnboxDeep(value);
        if (!ReferenceEquals(plain, value) && plain is List<object> { Count: 0 } && value is IApexCollection
            && TypeName(value.GetType().GetGenericArguments()[0]) is { } type)
            W23BDeclared.AddOrUpdate(plain, type);
        return plain;
    }

    private static string W23BDeclaredType(object bound) => W23BDeclared.TryGetValue(bound, out var type) ? type : null;

    private static void W23BCheckAggregated(string target, string fn, string arg, HashSet<string> keys)
    {
        var parts = arg.Split('.');
        var owner = target;
        for (var i = 0; i < parts.Length - 1 && owner != null; i++)
        {
            var refs = SoqlCompat.Relationship(owner, parts[i])?.getReferenceTo();
            owner = refs is { Count: 1 } ? Known(refs[0].ToString()) : null;
        }
        if (owner == null) return;
        if (Describe(owner, parts[^1]) is { Type: "boolean" } || SoqlCompat.Field(owner, parts[^1]) is { Metadata: null } b && b.getType() == DisplayType.BOOLEAN && !b.isCustom()) throw new QueryException($"field {arg} does not support aggregate operator {fn}");
        if (keys.Contains(arg) && SoqlCompat.Describe(target, arg, out var poly) is { } f && !poly)
            throw new QueryException("Grouped field should not be aggregated: " + f.getName());
    }

    private static void W23BCheckHavingAggregates(string target, SoqlCompat.Shape shape, HashSet<string> keys)
    {
        if (shape.Get("HAVING") is not { } having) return;
        foreach (Match m in W23BAnyAggCall.Matches(DataCompatRuntime.Mask(having)))
            W23BCheckAggregated(target, m.Groups[1].Value.ToUpperInvariant(), m.Groups[2].Value, keys);
    }
}

public partial class AggregateResult
{
    public SObjectType getSObjectType() => SchemaCatalog.GetType("AggregateResult");
    public bool UserIsSet(string field) => SoqlCompat.Same(field, "Id") ? true : throw new SObjectException("Invalid field: " + field);
    public bool isSet(string field) => UserIsSet(field);
}

public partial class SObject
{
    private bool W23BAggregateSet(string field) => CompleteAggregate && field != null && (SoqlCompat.Same(field, "Id") ? true : throw new SObjectException("Invalid field: " + field));
}

public static partial class SoqlAggregate
{
    // MIN and MAX of an Integer field stay Integers.
    private static object W23BExtremum(Expr e, object value) =>
        e.Fn is "min" or "max" && value is decimal d && e.Field?.getType() == DisplayType.INTEGER && d == decimal.Truncate(d) && d >= int.MinValue && d <= int.MaxValue ? (int)d : value;
}
