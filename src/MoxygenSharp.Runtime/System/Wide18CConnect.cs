using System.Collections.Concurrent;
using System.Reflection;
using Apex.System;

namespace ConnectApi;

// ConnectApi representations compare and print by their fields.
public abstract class Wide18CValue
{
    private static readonly ConcurrentDictionary<global::System.Type, PropertyInfo[]> Props = new();

    private PropertyInfo[] Fields => Props.GetOrAdd(GetType(), t => t.GetProperties(BindingFlags.Public | BindingFlags.Instance)
        .Where(p => p.GetIndexParameters().Length == 0 && char.IsLower(p.Name[0])).OrderBy(p => p.Name, StringComparer.Ordinal).ToArray());

    public override string ToString() => "ConnectApi." + GetType().Name + "[" + string.Join(", ", Fields.Select(p => p.Name + "=" + Wide18CFlow.Text(p.GetValue(this)))) + "]";

    public override bool Equals(object obj)
    {
        if (ReferenceEquals(this, obj)) return true;
        if (obj is not Wide18CValue || obj.GetType() != GetType()) return false;
        foreach (var p in Fields)
        {
            object a = p.GetValue(this), b = p.GetValue(obj);
            if (a is IApexCollection c ? b == null || !c.ApexEquals(b) : !Equals(a, b)) return false;
        }
        return true;
    }

    public override int GetHashCode()
    {
        var hash = 17;
        foreach (var p in Fields)
        {
            var v = p.GetValue(this);
            hash = unchecked(hash * 31 + (v is IApexCollection c ? c.ApexHashCode() : v?.GetHashCode() ?? 0));
        }
        return hash;
    }

    private static ID Parse(string id)
    {
        try { return ID.valueOf(id); }
        catch (global::System.Exception) { return null; }
    }

    internal static void CheckPicklistArgs(string objectApiName, string recordTypeId)
    {
        if (objectApiName == null) throw new ConnectApiException("Parameter required: objectApiName");
        if (recordTypeId == null) throw new ConnectApiException("Parameter required: recordTypeId");
        if (Parse(recordTypeId) is not { } id || !id.to15().StartsWith("012", StringComparison.Ordinal))
            throw new ConnectApiException($"Illegal value for parameter: 'recordTypeId': {recordTypeId}");
    }

    // The platform uses one master record type id for every object.
    internal static RecordTypeDef Master(string objectApiName, string recordTypeId) =>
        Parse(recordTypeId)?.to15() == "012000000000000" ? RecordTypeCatalog.InfosFor(objectApiName).FirstOrDefault(r => r.Master) : null;
}

public partial class BatchInput
{
    public override string ToString() => $"[input={Wide18CFlow.Text(input)}, binaries=()]";
}

public partial class BinaryInput
{
    public override string ToString() => $"[blobValue={Wide18CFlow.Text(Data)}, contentType={Wide18CFlow.Text(ContentType)}, filename={Wide18CFlow.Text(Filename)}]";
}
