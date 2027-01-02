using System.Collections.Concurrent;
using System.Globalization;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using ClrType = System.Type;

namespace Apex.System;

[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class MoxygenStubbableAttribute : Attribute
{
    public MoxygenStubbableAttribute(bool onlyPrivateConstructors) => OnlyPrivateConstructors = onlyPrivateConstructors;
    public bool OnlyPrivateConstructors { get; }
}

/// <summary>
/// Backs Test.createStub for Apex classes. Stub state lives outside the instance,
/// so transpiled classes gain no fields and ordinary instances are unaffected.
/// </summary>
public static partial class ClassStubs
{
    private sealed class State
    {
        public StubProvider Provider;
    }

    private static readonly ConditionalWeakTable<object, State> Stubs = new();
    private static readonly ConcurrentDictionary<ClrType, ClrType> AbstractStubs = new();
    private static ModuleBuilder module;

    // Cheap fast path checked by every instrumented method.
    public static bool Any;

    public static bool IsStub(object instance) => Stubs.TryGetValue(instance, out _);
    internal static object ProviderOf(object instance) => Stubs.TryGetValue(instance, out var state) ? state.Provider : null;

    public static object Create(ClrType type, StubProvider provider)
    {
        var marker = type.IsClass ? type.GetCustomAttribute<MoxygenStubbableAttribute>(false) : null;
        if (marker == null)
        {
            throw new TypeException($"Test.createStub() cannot be called for {type.Name}: only top-level Apex classes and interfaces can be stubbed");
        }

        if (marker.OnlyPrivateConstructors)
        {
            throw new TypeException($"Test.createStub() cannot be called for {type.Name}: the class has only private constructors");
        }

        if (type.GetInterfaces().Any(i => i.IsGenericType &&
            (i.GetGenericTypeDefinition() == typeof(Database.Batchable<>) || i.GetGenericTypeDefinition() == typeof(Batchable<>))))
        {
            throw new TypeException($"Test.createStub() cannot be called for {type.Name}: Batchable classes cannot be stubbed");
        }

        RuntimeHelpers.RunClassConstructor(type.TypeHandle);
        var concrete = type.IsAbstract ? AbstractStubs.GetOrAdd(type, EmitAbstractStub) : type;
        var stub = RuntimeHelpers.GetUninitializedObject(concrete);
        Stubs.Add(stub, new State { Provider = provider });
        Any = true;
        return stub;
    }

    public static void InvokeVoid(object stub, string name, ClrType[] parameterTypes, string[] parameterNames, object[] args) =>
        Dispatch(stub, name, typeof(void), parameterTypes, parameterNames, args);

    public static T Invoke<T>(object stub, string name, ClrType[] parameterTypes, string[] parameterNames, object[] args)
    {
        var result = Dispatch(stub, name, typeof(T), parameterTypes, parameterNames, args);
        return result is T typed ? typed : (T)Convert(result, typeof(T));
    }

    private static object Dispatch(object stub, string name, ClrType returnType, ClrType[] parameterTypes, string[] parameterNames, object[] args)
    {
        if (name.EndsWith("_kw", StringComparison.Ordinal) && name[..^3].ToLowerInvariant() is "with" or "without" or "inherited" or "tolabel") name = name[..^3];
        Stubs.TryGetValue(stub, out var state);
        if (state?.Provider == null) throw new NullPointerException("Attempt to de-reference a null object");
        var types = new List<Type>();
        if (parameterTypes != null)
        {
            foreach (var parameterType in parameterTypes) types.add(Describe(parameterType));
        }

        return state.Provider.handleMethodCall(stub, name, Describe(returnType), types, new List<string>(parameterNames), new List<object>(args));
    }

    public static Type Describe(ClrType type)
    {
        var clr = ApexBoxing.Underlying(type) ?? Nullable.GetUnderlyingType(type) ?? type;
        return new Type(clr, ApexName(clr));
    }

    private static string ApexName(ClrType type)
    {
        type = ApexBoxing.Underlying(type) ?? type;
        if (type == typeof(void)) return "void";
        if (type == typeof(int)) return "Integer";
        if (type == typeof(long)) return "Long";
        if (type == typeof(decimal)) return "Decimal";
        if (type == typeof(double)) return "Double";
        if (type == typeof(bool)) return "Boolean";
        if (type == typeof(string)) return "String";
        if (type == typeof(object)) return "Object";
        if (type == typeof(ID)) return "Id";
        if (type.IsArray) return $"List<{ApexName(type.GetElementType())}>";
        if (type.IsGenericType)
        {
            var name = type.Name[..type.Name.IndexOf('`')];
            return $"{name}<{string.Join(",", type.GetGenericArguments().Select(ApexName))}>";
        }

        return type.IsNested ? $"{type.DeclaringType.Name}.{type.Name}" : type.Name;
    }

    public static object Convert(object value, ClrType target)
    {
        if (target == typeof(void)) return null;
        var underlying = Nullable.GetUnderlyingType(target);
        var type = underlying ?? target;
        if (value == null) return type.IsValueType && underlying == null ? Activator.CreateInstance(type) : null;
        if (type.IsInstanceOfType(value)) return value;
        value = ApexBoxing.Unbox(value);
        if (type.IsInstanceOfType(value)) return value;
        var wrapped = ApexBoxing.Underlying(type);
        if (wrapped != null) return ApexBoxing.Wrap(Convert(value, wrapped), type);

        var source = value.GetType();
        if (IsNumber(source) && IsNumber(type))
        {
            return global::System.Convert.ChangeType(value, type, CultureInfo.InvariantCulture);
        }

        if (type == typeof(ID) && value is string text) return ID.valueOf(text);
        if (type == typeof(string) && value is ID id) return id.ToString();
        if (type == typeof(Type) && value is ClrType clr) return (Type)clr;

        if (type.IsArray && value is IList items)
        {
            var element = type.GetElementType();
            var array = Array.CreateInstance(element, items.Count);
            for (var i = 0; i < items.Count; i++) array.SetValue(Convert(items[i], element), i);
            return array;
        }

        if (type.IsGenericType)
        {
            var definition = type.GetGenericTypeDefinition();
            var arguments = type.GetGenericArguments();
            if ((definition == typeof(List<>) || definition == typeof(Set<>)) && value is IEnumerable sequence && value is not string && value is not IDictionary)
            {
                var copy = Activator.CreateInstance(type);
                var add = type.GetMethod("Add", arguments);
                foreach (var item in sequence) add.Invoke(copy, new[] { Convert(item, arguments[0]) });
                return copy;
            }

            if (definition == typeof(Map<,>) && value is IDictionary map)
            {
                var copy = (IDictionary)Activator.CreateInstance(type);
                foreach (DictionaryEntry entry in map) copy[Convert(entry.Key, arguments[0])] = Convert(entry.Value, arguments[1]);
                return copy;
            }
        }

        throw new TypeException($"Invalid conversion from runtime type {ApexName(source)} to {(type.IsGenericType ? ApexCovariance.Name(type) : ApexName(type))}");
    }

    private static bool IsNumber(ClrType type) =>
        type == typeof(int) || type == typeof(long) || type == typeof(decimal) || type == typeof(double) || type == typeof(short) || type == typeof(float);

    // Abstract classes need a concrete subclass; its methods forward to the same dispatcher.
    private static ClrType EmitAbstractStub(ClrType type)
    {
        lock (AbstractStubs)
        {
            module ??= AssemblyBuilder.DefineDynamicAssembly(new AssemblyName("MoxygenClassStubs"), AssemblyBuilderAccess.Run).DefineDynamicModule("MoxygenClassStubs");
            // No namespace keeps the generated type out of the Type.forName index.
            var builder = module.DefineType($"{type.Name}__Stub{AbstractStubs.Count}", TypeAttributes.Public | TypeAttributes.Sealed, type);
            foreach (var method in type.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Where(m => m.IsAbstract))
            {
                var parameters = method.GetParameters();
                var parameterTypes = parameters.Select(p => p.ParameterType).ToArray();
                var impl = builder.DefineMethod(method.Name,
                    (method.Attributes & MethodAttributes.MemberAccessMask) | MethodAttributes.Virtual | MethodAttributes.HideBySig,
                    method.ReturnType, parameterTypes);
                var il = impl.GetILGenerator();
                il.Emit(OpCodes.Ldarg_0);
                il.Emit(OpCodes.Ldstr, method.Name);
                EmitArray(il, typeof(ClrType), parameters.Length, i =>
                {
                    il.Emit(OpCodes.Ldtoken, parameterTypes[i]);
                    il.Emit(OpCodes.Call, typeof(ClrType).GetMethod(nameof(ClrType.GetTypeFromHandle)));
                });
                EmitArray(il, typeof(string), parameters.Length, i => il.Emit(OpCodes.Ldstr, parameters[i].Name ?? ""));
                EmitArray(il, typeof(object), parameters.Length, i =>
                {
                    il.Emit(OpCodes.Ldarg, (short)(i + 1));
                    if (parameterTypes[i].IsValueType) il.Emit(OpCodes.Box, parameterTypes[i]);
                });
                il.Emit(OpCodes.Call, method.ReturnType == typeof(void)
                    ? typeof(ClassStubs).GetMethod(nameof(InvokeVoid))
                    : typeof(ClassStubs).GetMethod(nameof(Invoke)).MakeGenericMethod(method.ReturnType));
                il.Emit(OpCodes.Ret);
                builder.DefineMethodOverride(impl, method);
            }

            return builder.CreateType();
        }
    }

    private static void EmitArray(ILGenerator il, ClrType element, int length, Action<int> emitItem)
    {
        il.Emit(OpCodes.Ldc_I4, length);
        il.Emit(OpCodes.Newarr, element);
        for (var i = 0; i < length; i++)
        {
            il.Emit(OpCodes.Dup);
            il.Emit(OpCodes.Ldc_I4, i);
            emitItem(i);
            il.Emit(OpCodes.Stelem_Ref);
        }
    }
}
