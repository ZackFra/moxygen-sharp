using System.Text.RegularExpressions;
using System.Xml.Linq;
using static Apex.System.FlowValues;

namespace Apex.System;

// Transform elements that map one source collection or value onto a target.
internal sealed partial class FlowExecution
{
    private const string EachItem = "[$EachItem]";
    private static readonly Regex EachSource = new(@"([A-Za-z_$][\w$.]*)\[\$EachItem\]");

    private void Transform(XElement node)
    {
        var actions = node.All("transformValues").SelectMany(v => v.All("transformValueActions")).ToArray();
        foreach (var action in actions)
        {
            var kind = action.Str("transformType") ?? "Map";
            if (kind != "Map") throw new FlowException("The transform type " + kind + " isn't supported (" + node.Str("name") + ").");
        }

        var dataType = node.Str("dataType");
        var objectType = node.Str("objectType");
        var shape = new FlowVariable { Name = node.Str("name"), DataType = dataType, ObjectType = objectType, ApexClass = node.Str("apexClass") };
        var source = actions.Select(a => EachSource.Match(a.Child("value")?.Value ?? "")).FirstOrDefault(m => m.Success)?.Groups[1].Value;

        object Build()
        {
            if (actions.All(a => a.Str("outputFieldApiName") == null))
                return actions.Length == 0 ? null : Scalar(shape, Value(actions[0].Child("value")));
            object target = dataType == "SObject" ? SchemaCatalog.NewSObject(RequireObject(objectType))
                : dataType == "Apex" && FindType(shape.ApexClass) is { } apex ? Activator.CreateInstance(apex, true)
                : new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
            foreach (var action in actions)
            {
                var field = action.Str("outputFieldApiName");
                if (field == null) continue;
                var value = Value(action.Child("value"));
                if (target is SObject record) WriteField(record, field, value);
                else if (target is Dictionary<string, object> map) map[field] = value;
                else SetMember(target, field, value);
            }
            return target;
        }

        if (!node.Flag("isCollection"))
        {
            values[shape.Name] = Build();
            return;
        }

        var result = new List<object>();
        if (source == null)
        {
            var single = Build();
            if (single is IList many) result.AddRange(many.Cast<object>());
            else if (single != null) result.Add(single);
        }
        else
        {
            var items = (Resolve(source) as IList)?.Cast<object>().ToArray() ?? Array.Empty<object>();
            var key = source + EachItem;
            try
            {
                foreach (var item in items)
                {
                    values[key] = item;
                    result.Add(Build());
                }
            }
            finally { values.Remove(key); }
        }
        values[shape.Name] = result;
    }
}
