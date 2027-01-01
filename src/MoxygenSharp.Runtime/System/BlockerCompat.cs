namespace Apex.System;

// Apex accepts any object as an assertion message.
public static partial class Assert
{
    private static string MessageText(object message) => message == null ? null : global::System.Convert.ToString(message);

    public static void areEqual(object expected, object actual, object message) => areEqual(expected, actual, MessageText(message));
    public static void areNotEqual(object expected, object actual, object message) => areNotEqual(expected, actual, MessageText(message));
    public static void fail(object message) => fail(MessageText(message));
    public static void isTrue(bool condition, object message) => isTrue(condition, MessageText(message));
    public static void isFalse(bool condition, object message) => isFalse(condition, MessageText(message));
    public static void isNull(object value, object message) => isNull(value, MessageText(message));
    public static void isNotNull(object value, object message) => isNotNull(value, MessageText(message));
    public static void isInstanceOfType(object instance, Type expectedType, object msg) => isInstanceOfType(instance, expectedType, MessageText(msg));
    public static void isNotInstanceOfType(object instance, Type expectedType, object msg) => isNotInstanceOfType(instance, expectedType, MessageText(msg));
}

public static partial class ApexAssert
{
    public static void areEqual(object expected, object actual, object message) => areEqual(expected, actual, message == null ? null : global::System.Convert.ToString(message));
    public static void areNotEqual(object expected, object actual, object message) => areNotEqual(expected, actual, message == null ? null : global::System.Convert.ToString(message));
}

// Safe navigation on enums, which C# rejects for non-nullable value types.
public static class ApexEnumSafe
{
    public static string Name<T>(T value) where T : struct, Enum => value.name();
    public static string Name<T>(T? value) where T : struct, Enum => value is { } v ? v.name() : null;
    public static int Ordinal<T>(T value) where T : struct, Enum => value.ordinal();
    public static int? Ordinal<T>(T? value) where T : struct, Enum => value is { } v ? v.ordinal() : null;
}
