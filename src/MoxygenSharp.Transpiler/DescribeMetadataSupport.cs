using System.Text.Json;
using System.Xml.Linq;

namespace MoxygenSharp.Transpiler;

// Reads the describe attributes of custom object and field metadata and
// carries them to the runtime as JSON.
public static class DescribeMetadataSupport
{
    public static string ReadObject(string path)
    {
        var root = MetadataXml.Load(path).Root;
        if (root == null)
        {
            return null;
        }

        var nameField = root.Element(root.Name.Namespace + "nameField");
        var values = new Dictionary<string, object>();
        Text(values, "Label", root, "label");
        Text(values, "PluralLabel", root, "pluralLabel");
        Flag(values, "EnableSearch", root, "enableSearch");
        if (nameField != null)
        {
            var field = ReadFieldValues(nameField);
            field["IsNameField"] = true;
            values["NameField"] = field;
        }

        return values.Count == 0 ? null : JsonSerializer.Serialize(values);
    }

    public static string ReadField(XElement root) => root == null ? null : JsonSerializer.Serialize(ReadFieldValues(root));

    private static Dictionary<string, object> ReadFieldValues(XElement root)
    {
        var values = new Dictionary<string, object>();
        Text(values, "Type", root, "type");
        Text(values, "Label", root, "label");
        Text(values, "InlineHelpText", root, "inlineHelpText");
        Text(values, "DefaultValue", root, "defaultValue");
        Text(values, "DisplayFormat", root, "displayFormat");
        Text(values, "DeleteConstraint", root, "deleteConstraint");
        Number(values, "Length", root, "length");
        Number(values, "Precision", root, "precision");
        Number(values, "RelationshipOrder", root, "relationshipOrder");
        if (long.TryParse(Value(root, "startingNumber"), out var start))
        {
            values["StartingNumber"] = start;
        }

        Flag(values, "Required", root, "required");
        Flag(values, "Unique", root, "unique");
        Flag(values, "CaseSensitive", root, "caseSensitive");
        Flag(values, "ExternalId", root, "externalId");
        Flag(values, "Reparentable", root, "reparentableMasterDetail");
        Flag(values, "WriteRequiresMasterRead", root, "writeRequiresMasterRead");
        var valueSet = root.Element(root.Name.Namespace + "valueSet");
        if (valueSet != null)
        {
            Flag(values, "Restricted", valueSet, "restricted");
            if (GlobalValueSetSupport.IsRestricted(valueSet))
            {
                values["Restricted"] = true;
            }
        }

        return values;
    }

    public static string Literal(string json) => json == null ? "null" : "@\"" + json.Replace("\"", "\"\"") + "\"";

    private static string Value(XElement parent, string name)
    {
        var value = parent.Element(parent.Name.Namespace + name)?.Value;
        return string.IsNullOrWhiteSpace(value) ? null : value;
    }

    private static void Text(Dictionary<string, object> values, string key, XElement parent, string name)
    {
        var value = Value(parent, name);
        if (value != null) values[key] = value;
    }

    private static void Number(Dictionary<string, object> values, string key, XElement parent, string name)
    {
        if (int.TryParse(Value(parent, name), out var value)) values[key] = value;
    }

    private static void Flag(Dictionary<string, object> values, string key, XElement parent, string name)
    {
        if (string.Equals(Value(parent, name)?.Trim(), "true", StringComparison.OrdinalIgnoreCase)) values[key] = true;
    }
}
