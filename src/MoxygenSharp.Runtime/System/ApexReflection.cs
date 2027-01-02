using System.Reflection;
using ClrType = global::System.Type;

namespace Apex.System;

// Type.forName and Type.newInstance as user Apex sees them. Moxygen keeps the lenient Type.forName.
public static partial class ApexReflection
{
    private static readonly Dictionary<string, (ClrType Type, string Name)> Primitives = new(StringComparer.OrdinalIgnoreCase)
    {
        ["String"] = (typeof(string), "String"), ["Integer"] = (typeof(int), "Integer"), ["Long"] = (typeof(long), "Long"),
        ["Double"] = (typeof(double), "Double"), ["Decimal"] = (typeof(decimal), "Decimal"), ["Boolean"] = (typeof(bool), "Boolean"),
        ["Object"] = (typeof(object), "Object"), ["Id"] = (typeof(ID), "Id"), ["Date"] = (typeof(Date), "Date"),
        ["Datetime"] = (typeof(Datetime), "Datetime"), ["Time"] = (typeof(Time), "Time"), ["Blob"] = (typeof(Blob), "Blob"),
        ["SObject"] = (typeof(SObject), "SObject"),
    };

    private static readonly HashSet<string> SchemaTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "SObjectType", "SObjectField", "DescribeSObjectResult", "DescribeFieldResult", "ChildRelationship", "RecordTypeInfo",
        "DisplayType", "SoapType", "PicklistEntry", "FieldSet", "FieldSetMember",
    };

    private static readonly Lazy<ClrType[]> Builtins = new(() => typeof(Type).Assembly.GetTypes()
        .Where(t => (t.IsPublic || t.IsNestedPublic) && !t.IsGenericTypeDefinition && !typeof(SObject).IsAssignableFrom(t)).ToArray());

    private static readonly object Gate = new();
    private static Dictionary<string, ClrType> users;
    private static int indexed = -1;

    private static bool Eq(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    private static Dictionary<string, ClrType> Users()
    {
        var assemblies = AppDomain.CurrentDomain.GetAssemblies();
        lock (Gate)
        {
            if (users != null && indexed == assemblies.Length) return users;
            var index = new Dictionary<string, ClrType>(StringComparer.OrdinalIgnoreCase);
            foreach (var assembly in assemblies)
            {
                if (assembly == typeof(Type).Assembly || assembly.IsDynamic) continue;
                if (!assembly.GetReferencedAssemblies().Any(r => r.Name == typeof(Type).Assembly.GetName().Name)) continue;
                ClrType[] types;
                try { types = assembly.GetTypes(); }
                catch (ReflectionTypeLoadException e) { types = e.Types.Where(t => t != null).ToArray(); }
                foreach (var t in types)
                {
                    if (string.IsNullOrEmpty(t.Namespace) || t.Name.Contains('<') || t.IsGenericTypeDefinition) continue;
                    var key = ApexExceptions.QualifiedName(t);
                    if (typeof(SObject).IsAssignableFrom(t)) index[key] = t;
                    else index.TryAdd(key, t);
                }
            }

            IndexSourceNames(index);
            users = index;
            indexed = assemblies.Length;
            return index;
        }
    }

    private static ClrType Record(string name)
    {
        if (Users().TryGetValue(name, out var t) && typeof(SObject).IsAssignableFrom(t)) return t;
        return typeof(Type).Assembly.GetType("Apex.SObjects." + name, false, true);
    }

    private static Type RecordType(string name)
    {
        var t = Record(name);
        if (t != null) return new Type(t, t.Name);
        if (!SchemaCatalog.Contains(name)) return null;
        var record = SchemaCatalog.NewSObject(name);
        return new Type(record.GetType(), record.ApiName);
    }

    private static Type User(string name)
    {
        if (!Users().TryGetValue(name, out var t)) return null;
        return new Type(t, SourceName(t));
    }

    internal static bool IsSchemaType(string name) => SchemaTypes.Contains(name);

    private static Type Schema(string name)
    {
        if (!SchemaTypes.Contains(name)) return null;
        var t = Builtins.Value.FirstOrDefault(b => Eq(b.Name, name));
        return t == null ? null : new Type(t, "Schema." + t.Name);
    }

    private static Type SystemType(string name)
    {
        if (SchemaTypes.Contains(name) || Primitives.ContainsKey(name)) return null;
        var t = Builtins.Value.FirstOrDefault(b => !b.IsNested && b.Namespace == "Apex.System" && Eq(b.Name, name));
        if (t == typeof(Limits)) return null;
        if (t == null && MoreSystemType(name) is { } more) return more;
        if (t == null && Raw.TryGetValue(name, out var raw)) return new Type(raw.Type, raw.Name);
        return t == null ? null : new Type(t, "System." + t.Name);
    }

    // Generic built-ins named without type arguments.
    private static readonly Dictionary<string, (ClrType Type, string Name)> Raw = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Iterable"] = (typeof(Iterable<object>), "System.Iterable"), ["Iterator"] = (typeof(Iterator<object>), "System.Iterator"),
        ["Comparator"] = (typeof(Comparator<object>), "System.Comparator"), ["List"] = (typeof(List<object>), "List<Object>"),
        ["Set"] = (typeof(Set<object>), "Set<Object>"), ["Map"] = (typeof(Map<object, object>), "Map<Object,Object>"),
    };

    private static Type Nested(string outer, string name)
    {
        if (Eq(outer, "Database") && Eq(name, "Batchable")) return new Type(typeof(Database.Batchable<object>), "Database.Batchable");
        var t = Builtins.Value.FirstOrDefault(b => b.IsNested && Eq(b.DeclaringType.Name, outer) && Eq(b.Name, name));
        return t == null ? null : new Type(t, Namespace(t.DeclaringType) + "." + t.Name);
    }

    public static Type ForName(string name) => Padded(Required(name)) ? null : Checked(Resolve(name));

    private static Type Resolve(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return null;
        name = name.Trim();
        if (name.EndsWith("]")) return null;
        if (name.Contains('<')) return Generic(name);
        if (Primitives.TryGetValue(name, out var p)) return new Type(p.Type, p.Name);

        name = ProjectNamespace.Local(name);
        var dot = name.IndexOf('.');
        if (dot > 0 && ProjectNamespace.Is(name.Substring(0, dot))) return User(name.Substring(dot + 1)) ?? RecordType(name.Substring(dot + 1));
        if (dot < 0) return User(name) ?? RecordType(name) ?? Schema(name) ?? SystemType(name);

        var outer = name.Substring(0, dot);
        var rest = name.Substring(dot + 1);
        if (Eq(outer, "Schema")) return RecordType(rest) ?? Schema(rest);
        if (Eq(outer, "System")) return SystemType(rest) ?? (rest.Contains('.') ? Resolve(rest) : null);
        return User(name) ?? Nested(outer, rest);
    }

    public static Type ForName(string namespaceName, string name) => Checked(Resolve(namespaceName, Required(name)));

    private static Type Resolve(string namespaceName, string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return null;
        if (string.IsNullOrEmpty(namespaceName)) return ForName(name);
        if (ProjectNamespace.Is(namespaceName)) return User(name) ?? RecordType(name);
        if (Eq(namespaceName, "Schema")) return Schema(name);
        if (Eq(namespaceName, "System")) return SystemType(name);
        return Nested(namespaceName, name);
    }

    private static Type Generic(string name)
    {
        var open = name.IndexOf('<');
        if (!name.EndsWith(">")) return null;
        var head = name.Substring(0, open).Trim();
        if (head.StartsWith("System.", StringComparison.OrdinalIgnoreCase)) head = head.Substring(7);
        if (Eq(head, "Database.Batchable")) return Nested("Database", "Batchable");
        if (RawGeneric(head, out var raw)) return new Type(raw.Type, raw.Name);
        var def = head.ToLowerInvariant() switch { "list" => typeof(List<>), "set" => typeof(Set<>), "map" => typeof(Map<,>), _ => null };
        if (def == null) return null;

        var parts = new global::System.Collections.Generic.List<string>();
        var body = name.Substring(open + 1, name.Length - open - 2);
        int depth = 0, start = 0;
        for (var i = 0; i < body.Length; i++)
        {
            if (body[i] == '<') depth++;
            else if (body[i] == '>') depth--;
            else if (body[i] == ',' && depth == 0) { parts.Add(body.Substring(start, i - start)); start = i + 1; }
        }

        parts.Add(body.Substring(start));
        if (parts.Count != def.GetGenericArguments().Length) return null;
        var args = parts.Select(Resolve).ToArray();
        if (args.Any(a => a == null)) return null;
        var clr = def.MakeGenericType(args.Select(a => a.clr()).ToArray());
        var text = string.Join(",", args.Select(a => a.clr() == typeof(object) ? "ANY" : a.getName()));
        return new Type(clr, def.Name[..def.Name.IndexOf('`')] + "<" + text + ">");
    }
}

public partial class Type
{
    internal static string LiteralName(ClrType type) =>
        type == typeof(int) ? "Integer" : type == typeof(long) ? "Long" : Wide16CName(type) is { } known ? known :
        type.DeclaringType?.Name == "MoxygenFlowInterviews" ? (type.IsDefined(typeof(MissingFlowAttribute), false) ? "Flow.Interview" : "Flow.Interview." + type.Name) :
        type.DeclaringType == typeof(Database) ? "Database." + type.Name.Split('`')[0] :
        type == typeof(Exception) ? "Exception" :
        type == typeof(HTTPCalloutMock) ? "System.HttpCalloutMock" :
        type.Assembly == typeof(Type).Assembly && typeof(Exception).IsAssignableFrom(type) ? ApexExceptions.TypeName(type) :
        type.IsGenericType && type.Assembly == typeof(Type).Assembly && type.GetGenericTypeDefinition() is var def && (def == typeof(List<>) || def == typeof(Set<>) || def == typeof(Map<,>)) ? ApexCovariance.Name(type) :
        type.IsNested && type.Assembly != typeof(Type).Assembly ? ApexReflection.SourceName(type) :
        type.Assembly == typeof(Type).Assembly && type.Namespace == "Apex.System" && !type.IsNested && !type.IsGenericType &&
            type != typeof(Date) && type != typeof(Datetime) && type != typeof(Time) && type != typeof(Blob) && type != typeof(ID) &&
            !typeof(SObject).IsAssignableFrom(type) && !ApexReflection.IsSchemaType(type.Name) ? "System." + type.Name : type.Name;

    internal object Construct()
    {
        if (clrType == typeof(Address)) return new Address();
        if (clrType == typeof(Location)) return new Location(null, null);
        if (clrType == null || clrType.IsAbstract || clrType.IsInterface || clrType.IsValueType || clrType == typeof(string) ||
            clrType.GetConstructor(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, ClrType.EmptyTypes, null) == null)
            throw new TypeException(Unconstructable());
        try { return Activator.CreateInstance(clrType, true); }
        catch (TargetInvocationException e) when (e.InnerException != null && clrType.Assembly != typeof(Type).Assembly)
        {
            Wide16ACompat.FromNewInstance(e.InnerException);
            global::System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(e.InnerException).Throw();
            throw;
        }
    }
}
