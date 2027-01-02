using ClrType = global::System.Type;

namespace Apex.System;

public static partial class ApexReflection
{
    private static Type Checked(Type type) => type?.ForUser();

    private static string Required(string name)
    {
        if (name == null) throw new NullPointerException("Attempt to de-reference a null object");
        return name;
    }

    private static bool Padded(string name) => name.Length > 0 && (char.IsWhiteSpace(name[0]) || char.IsWhiteSpace(name[^1]));

    private static string Namespace(ClrType outer) => outer.Name is "Dom" or "Cache" or "EventBus" ? outer.Name.ToLowerInvariant() : outer.Name;

    internal static string NestedName(ClrType type) =>
        type.IsNested && type.Assembly == typeof(Type).Assembly && !type.IsGenericType && type.DeclaringType.DeclaringType == null
        && type.DeclaringType.Name is "Messaging" or "Auth" or "Dom" or "Cache" or "Metadata" or "EventBus" or "Approval" or "Search" or "System"
        && !typeof(Exception).IsAssignableFrom(type) ? Namespace(type.DeclaringType) + "." + type.Name : null;

    private static bool RawGeneric(string head, out (ClrType Type, string Name) raw) =>
        Raw.TryGetValue(head, out raw) && raw.Type.IsInterface;

    private static Type MoreSystemType(string name) =>
        Eq(name, "AccessLevel") ? new Type(typeof(System.AccessLevel), "System.AccessLevel") : null;
}

public partial class Type
{
    private bool forUser;
    internal Type ForUser() { forUser = true; return this; }

    internal static string Wide16CName(ClrType type) =>
        type == typeof(ID) ? "Id" :
        type.Assembly == typeof(Type).Assembly && !type.IsGenericType && ApexReflection.IsSchemaType(type.Name) ? "Schema." + type.Name :
        ApexReflection.NestedName(type);

    private static readonly HashSet<string> NoArg = new() { "Integer", "Long", "Date", "Datetime", "Time", "Type", "PageReference", "JSONParser", "JSONGenerator", "Url" };

    private bool Wide16CInstance(out object made)
    {
        made = null;
        if (!forUser || clrType == null) return false;
        if (clrType == typeof(string)) { made = ""; return true; }
        if (clrType == typeof(ID) || clrType == typeof(SObject) && name == "SObject" || typeof(Database.SaveResult).IsAssignableFrom(clrType))
            throw new TypeException(name + " cannot be constructed");
        if (clrType == typeof(JSONGenerator) || clrType == typeof(Url)) throw new TypeException(name + " does not have a no-arg constructor");
        return false;
    }

    private string Wide16CUnconstructable() =>
        clrType != null && name != null && clrType.Namespace != "Moxygen" && (clrType.IsEnum || NoArg.Contains(name.StartsWith("System.") ? name[7..] : name) && (clrType.Assembly == typeof(Type).Assembly || clrType.Namespace?.StartsWith("System") == true))
            ? name + " does not have a no-arg constructor" : null;

    private static bool Wide16CAssignable(Type target, Type source)
    {
        if (source == null) throw new NullPointerException("Attempt to de-reference a null object");
        return target.clrType == typeof(Iterable<object>) && source.clrType is { IsGenericType: true } s
            && (s.GetGenericTypeDefinition() == typeof(List<>) || s.GetGenericTypeDefinition() == typeof(Set<>));
    }
}

public static partial class Limits
{
    private static int quiet;

    // Queries the runtime issues on its own behalf use no SOQL limit.
    internal static T Unmetered<T>(Func<T> run)
    {
        quiet++;
        try { return run(); }
        finally { quiet--; }
    }

    internal static bool Quiet => quiet > 0;

    internal static void AddQueryRows(int rows)
    {
        if (quiet > 0 || rows <= 0) return;
        if (inLocator) { queryLocatorRows += rows; enforce(queryLocatorRows, getLimitQueryLocatorRows(), "Too many query locator rows: " + queryLocatorRows); }
        else { queryRows += rows; enforce(queryRows, getLimitQueryRows(), "Too many query rows: " + queryRows); }
    }
}

public partial class SObject
{
    internal int ChildRowCount() => children.Count == 0 ? 0 : children.Values.Sum(c => c?.Count ?? 0);
}
