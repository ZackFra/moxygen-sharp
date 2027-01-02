namespace Apex.System;

public static partial class ApexEnums
{
    public static List<T> Values<T>() where T : struct, Enum
    {
        var list = new List<T>();
        foreach (var value in Enum.GetValues<T>())
        {
            list.add(value);
        }

        return Wide22CLanguage.ReadOnly(list);
    }

    public static List<T?> NullableValues<T>() where T : struct, Enum
    {
        var list = new List<T?>();
        foreach (var value in Enum.GetValues<T>()) list.add(value);
        return Wide22CLanguage.ReadOnly(list);
    }
}
