using global::System.Text.Json;
using global::System.Text.RegularExpressions;

namespace Apex.System;

public class Pattern
{
    private readonly Regex regex;
    private Pattern(Regex regex) { this.regex = regex; }
    public static Pattern compile(string pattern) => new(new Regex(pattern));
    public Matcher matcher(string input) => new(regex, input);
    public static bool matches(string pattern, string input) => Regex.IsMatch(input ?? string.Empty, pattern);
}

public class Matcher
{
    private readonly Regex regex;
    private string input;
    private Match match;
    public Matcher(Regex regex, string input)
    {
        this.regex = regex;
        reset(input);
    }

    public Matcher reset(string input)
    {
        this.input = input ?? string.Empty;
        match = regex.Match(this.input);
        return this;
    }

    public bool matches() => match.Success && match.Value == input;
    public bool find() => match.Success;
    public string group() => match.Value;
    public string group(int index) => match.Groups[index].Value;
    public int groupCount() => match.Groups.Count - 1;
}

public enum JSONToken
{
    NOT_AVAILABLE, START_OBJECT, END_OBJECT, START_ARRAY, END_ARRAY, FIELD_NAME,
    VALUE_STRING, VALUE_NUMBER_INT, VALUE_NUMBER_FLOAT, VALUE_TRUE, VALUE_FALSE, VALUE_NULL
}

public class JSONParser
{
    private readonly List<(JSONToken Token, string Text)> tokens = new();
    private int index = -1;

    public JSONParser(string json)
    {
        var reader = new Utf8JsonReader(global::System.Text.Encoding.UTF8.GetBytes(json ?? "null"));
        string pendingName = null;
        while (reader.Read())
        {
            switch (reader.TokenType)
            {
                case JsonTokenType.StartObject:
                    tokens.Add((JSONToken.START_OBJECT, null));
                    break;
                case JsonTokenType.EndObject:
                    tokens.Add((JSONToken.END_OBJECT, null));
                    break;
                case JsonTokenType.StartArray:
                    tokens.Add((JSONToken.START_ARRAY, null));
                    break;
                case JsonTokenType.EndArray:
                    tokens.Add((JSONToken.END_ARRAY, null));
                    break;
                case JsonTokenType.PropertyName:
                    pendingName = reader.GetString();
                    tokens.Add((JSONToken.FIELD_NAME, pendingName));
                    break;
                case JsonTokenType.String:
                    tokens.Add((JSONToken.VALUE_STRING, reader.GetString()));
                    break;
                case JsonTokenType.Number:
                    var raw = reader.GetDecimal().ToString(global::System.Globalization.CultureInfo.InvariantCulture);
                    tokens.Add((raw.Contains('.') ? JSONToken.VALUE_NUMBER_FLOAT : JSONToken.VALUE_NUMBER_INT, raw));
                    break;
                case JsonTokenType.True:
                    tokens.Add((JSONToken.VALUE_TRUE, "true"));
                    break;
                case JsonTokenType.False:
                    tokens.Add((JSONToken.VALUE_FALSE, "false"));
                    break;
                case JsonTokenType.Null:
                    tokens.Add((JSONToken.VALUE_NULL, null));
                    break;
            }
        }
    }

    public JSONToken? nextToken()
    {
        index++;
        return index < tokens.Count ? tokens[index].Token : null;
    }

    public JSONToken getCurrentToken() => index >= 0 && index < tokens.Count ? tokens[index].Token : JSONToken.NOT_AVAILABLE;
    public string getText() => index >= 0 && index < tokens.Count ? tokens[index].Text : null;
    public string getCurrentName()
    {
        for (var i = index; i >= 0; i--)
        {
            if (tokens[i].Token == JSONToken.FIELD_NAME) return tokens[i].Text;
        }

        return null;
    }

    public int getIntegerValue() => int.Parse(getText() ?? "0");
    public decimal getDecimalValue() => decimal.Parse(getText() ?? "0", global::System.Globalization.CultureInfo.InvariantCulture);
    public bool getBooleanValue() => bool.Parse(getText() ?? "false");
    public void clearCurrentToken() { }
    public bool hasCurrentToken() => getCurrentToken() != JSONToken.NOT_AVAILABLE;
}

public static class JSON
{
    public static JSONGenerator createGenerator(bool pretty) => new();
    public static JSONParser createParser(string json) => new(json);
    public static string serialize(object value) => JsonSerializer.Serialize(ToPlain(value));
    public static string serializePretty(object value) => JsonSerializer.Serialize(ToPlain(value), new JsonSerializerOptions { WriteIndented = true });
    public static object deserializeUntyped(string json) => FromElement(JsonDocument.Parse(json).RootElement);

    public static object deserialize(string json, Type apexType)
    {
        var untyped = deserializeUntyped(json);
        if (apexType == null) return untyped;
        var instance = apexType.newInstance();
        if (instance is SObject sobj && untyped is Map<string, object> map)
        {
            PopulateSObject(sobj, map);
            return sobj;
        }

        if (untyped is Map<string, object> fields)
        {
            Populate(instance, fields);
        }

        return instance;
    }

    private static void Populate(object instance, Map<string, object> fields)
    {
        foreach (var key in fields.keySet())
        {
            var prop = instance.GetType().GetProperty(key) ?? instance.GetType().GetProperty(char.ToUpperInvariant(key[0]) + key.Substring(1));
            if (prop != null && prop.CanWrite)
            {
                prop.SetValue(instance, ConvertValue(fields.get(key), prop.PropertyType));
            }

            var field = instance.GetType().GetField(key);
            if (field != null) field.SetValue(instance, ConvertValue(fields.get(key), field.FieldType));
        }
    }

    private static object ConvertValue(object value, global::System.Type target)
    {
        if (value == null) return null;
        if (target == typeof(bool) || target == typeof(bool?)) return Convert.ToBoolean(value);
        if (target == typeof(string)) return Convert.ToString(value);
        if (target == typeof(ID)) return value is ID id ? id : ID.valueOf(Convert.ToString(value));
        if (value is Map<string, object> nested && target.IsClass && target != typeof(object) && target != typeof(string))
        {
            var child = typeof(SObject).IsAssignableFrom(target)
                ? SchemaCatalog.NewSObject(target.Name)
                : CreateInstance(target);
            if (child is SObject sobj)
            {
                PopulateSObject(sobj, nested);
                return sobj;
            }

            Populate(child, nested);
            return child;
        }

        if (target.IsGenericType && target.GetGenericTypeDefinition() == typeof(List<>))
        {
            var itemType = target.GetGenericArguments()[0];
            var list = (global::System.Collections.IList)Activator.CreateInstance(target);
            if (value is IEnumerable enumerable and not string)
            {
                foreach (var item in enumerable)
                {
                    if (item is Map<string, object> map)
                    {
                        var child = CreateInstance(itemType);
                        Populate(child, map);
                        list.Add(child);
                    }
                    else
                    {
                        list.Add(item);
                    }
                }
            }

            return list;
        }

        return value;
    }

    private static void PopulateSObject(SObject sobj, Map<string, object> map)
    {
        foreach (var key in map.keySet())
        {
            if (string.Equals(key, "attributes", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var value = map.get(key);
            if (value is Map<string, object> relation && relation.containsKey("records"))
            {
                var children = new List<SObject>();
                if (relation.get("records") is global::System.Collections.IEnumerable rows)
                {
                    foreach (var row in rows)
                    {
                        if (row is SObject child)
                        {
                            children.add(child);
                        }
                        else if (row is Map<string, object> childMap)
                        {
                            var typeName = "SObject";
                            if (childMap.get("attributes") is Map<string, object> attributes && attributes.get("type") is string named)
                            {
                                typeName = named;
                            }

                            var created = SchemaCatalog.NewSObject(typeName);
                            PopulateSObject(created, childMap);
                            children.add(created);
                        }
                    }
                }

                sobj.putSObjects(key, children);
                continue;
            }

            if (value is Map<string, object> parentMap && parentMap.get("attributes") is Map<string, object>)
            {
                var parentType = "SObject";
                if (parentMap.get("attributes") is Map<string, object> parentAttributes && parentAttributes.get("type") is string parentNamed)
                {
                    parentType = parentNamed;
                }

                var parent = SchemaCatalog.NewSObject(parentType);
                PopulateSObject(parent, parentMap);
                sobj.putSObject(key, parent);
                continue;
            }

            sobj.put(key, value);
        }
    }

    private static object CreateInstance(global::System.Type target)
    {
        if (target.GetConstructor(global::System.Type.EmptyTypes) != null)
        {
            return Activator.CreateInstance(target);
        }

        return global::System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(target);
    }

    private static object ToPlain(object value)
    {
        switch (value)
        {
            case null: return null;
            case SObject sobj:
                var dict = new Dictionary<string, object>();
                foreach (var pair in sobj.getPopulatedFieldsAsMap())
                {
                    dict[pair.Key] = ToPlain(pair.Value);
                }
                foreach (var parent in sobj.GetParents())
                {
                    dict[parent.Key] = ToPlain(parent.Value);
                }

                foreach (var child in sobj.GetChildren())
                {
                    dict[child.Key] = new Dictionary<string, object>
                    {
                        ["records"] = ToPlain(child.Value),
                        ["totalSize"] = child.Value?.size() ?? 0,
                        ["done"] = true
                    };
                }

                dict["attributes"] = new Dictionary<string, object> { ["type"] = sobj.ApiName };
                return dict;
            case Blob blob: return blob.toString();
            case ID id: return id.ToString();
            case Date d: return d.ToString();
            case Datetime dt: return dt.ToString();
            case Map<string, object> map:
                var m = new Dictionary<string, object>();
                foreach (var key in map.keySet()) m[key] = ToPlain(map.get(key));
                return m;
            case IEnumerable enumerable when value is not string:
                return enumerable.Cast<object>().Select(ToPlain).ToList();
            default: return value;
        }
    }

    private static object FromElement(JsonElement element)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                var map = new Map<string, object>();
                foreach (var prop in element.EnumerateObject()) map.put(prop.Name, FromElement(prop.Value));
                return map;
            case JsonValueKind.Array:
                var list = new List<object>();
                foreach (var item in element.EnumerateArray()) list.add(FromElement(item));
                return list;
            case JsonValueKind.String: return element.GetString();
            case JsonValueKind.Number:
                if (element.TryGetInt32(out var i)) return i;
                if (element.TryGetInt64(out var l)) return l;
                return element.GetDecimal();
            case JsonValueKind.True: return true;
            case JsonValueKind.False: return false;
            default: return null;
        }
    }
}

public class JSONGenerator
{
    private readonly Dictionary<string, object> values = new();
    private object written;
    public void writeStartObject() { }
    public void writeEndObject() { }
    public void writeStringField(string name, string value) => values[name] = value;
    public void writeObjectField(string name, object value) => values[name] = value;
    public void writeObject(object value) => written = value;
    public void writeBooleanField(string name, bool value) => values[name] = value;
    public void writeNumberField(string name, object value) => values[name] = value;
    public void writeNullField(string name) => values[name] = null;
    public void writeStartArray() { }
    public void writeEndArray() { }
    public void writeFieldName(string name) { }
    public void writeString(string value) { }
    public string getAsString() => JSON.serialize(written ?? values);
}

public static class JSONSupport
{
    public static JSONGenerator createGenerator(bool pretty) => new();
}
