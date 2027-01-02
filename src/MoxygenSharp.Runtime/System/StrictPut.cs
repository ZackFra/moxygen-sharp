using System.Collections.Concurrent;
using System.Runtime.CompilerServices;

namespace Apex.System;

public partial class DescribeFieldResult
{
    internal bool HasDeclaredType => Metadata != null;
}

// SObject.put from user Apex rejects values of the wrong type.
public partial class SObject
{
    private static readonly ConcurrentDictionary<(string, string), string> PutTypes = new();

    private static string PutTarget(string owner, string name)
    {
        if (owner == null || name == null || owner.EndsWith("__mdt", StringComparison.OrdinalIgnoreCase) || owner.EndsWith("__Share", StringComparison.OrdinalIgnoreCase)) return null;
        var custom = name.EndsWith("__c", StringComparison.OrdinalIgnoreCase);
        if (!custom && !StrictObject(owner) && owner is not ("User" or "Task" or "Event")) return null;
        if (PutTypes.TryGetValue((owner, name), out var hit)) return hit;
        var field = SoqlCompat.Field(owner, name);
        if (field == null) return null;
        string target = null;
        if ((!custom || field.HasDeclaredType) && !field.isCalculated() && !field.isAutoNumber())
            target = field.getType() switch
            {
                DisplayType.STRING or DisplayType.TEXTAREA or DisplayType.EMAIL or DisplayType.PHONE or DisplayType.URL or DisplayType.PICKLIST or DisplayType.MULTIPICKLIST => "String",
                DisplayType.REFERENCE or DisplayType.ID => "Id",
                DisplayType.INTEGER => "Integer",
                DisplayType.DOUBLE or DisplayType.CURRENCY or DisplayType.PERCENT => "Decimal",
                DisplayType.BOOLEAN => "Boolean",
                DisplayType.DATE => "Date",
                DisplayType.DATETIME => "Datetime",
                _ => null
            };
        return PutTypes[(owner, name)] = target;
    }

    private object CheckedPut(string name, object value)
    {
        var from = value switch
        {
            string => "String", ID _ => "Id", int => "Integer", long => "Long", decimal => "Decimal", double => "Double",
            bool => "Boolean", Date => "Date", Datetime _ => "Datetime", _ => null
        };
        if (from == null || PutTarget(ApiName, name) is not { } to || from == to) return value;
        switch (to, from)
        {
            case ("String", "Id"): return PutFromUser() ? value.ToString() : value;
            case ("Id", "String"): return value;
            case ("Decimal", "Integer" or "Long" or "Double"): return value;
            case ("Datetime", "Date"): return PutFromUser() ? ((Date)value).toDatetime() : value;
        }
        if (PutFromUser()) throw new SObjectException($"Illegal assignment from {from} to {to}");
        return value;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool PutFromUser() => CalledByUser();
}
