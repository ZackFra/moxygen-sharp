using global::System.Globalization;
using global::System.Reflection;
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
    public static JSONGenerator createGenerator(bool pretty) => new(pretty);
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

    private static object ToPlain(object value) =>
        ToPlain(value, new HashSet<object>(ReferenceEqualityComparer.Instance));

    private static object ToPlain(object value, HashSet<object> visiting)
    {
        switch (value)
        {
            case null: return null;
            case SObject sobj:
                var dict = new Dictionary<string, object>();
                foreach (var pair in sobj.getPopulatedFieldsAsMap())
                {
                    dict[pair.Key] = ToPlain(pair.Value, visiting);
                }
                foreach (var parent in sobj.GetParents())
                {
                    dict[parent.Key] = ToPlain(parent.Value, visiting);
                }

                foreach (var child in sobj.GetChildren())
                {
                    dict[child.Key] = new Dictionary<string, object>
                    {
                        ["records"] = ToPlain(child.Value, visiting),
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
            case Time t: return t.toString();
            case Map<string, object> map:
                var m = new Dictionary<string, object>();
                foreach (var key in map.keySet()) m[key] = ToPlain(map.get(key), visiting);
                return m;
            case IDictionary dictionary:
                var mapped = new Dictionary<string, object>();
                foreach (DictionaryEntry entry in dictionary)
                {
                    mapped[MapKey(entry.Key, visiting)] = ToPlain(entry.Value, visiting);
                }

                return mapped;
            case IEnumerable enumerable when value is not string:
                return enumerable.Cast<object>().Select(item => ToPlain(item, visiting)).ToList();
            default:
                if (IsJsonScalar(value)) return value;
                if (value.GetType().IsEnum) return value.ToString();
                return ToPlainApexObject(value, visiting);
        }
    }

    private static bool IsJsonScalar(object value) =>
        value is string or bool or byte or sbyte or short or ushort or int or uint or long or ulong or float or double or decimal or char;

    private static string MapKey(object key, HashSet<object> visiting)
    {
        if (key == null) return "null";
        var plain = ToPlain(key, visiting);
        if (plain is bool flag) return flag ? "true" : "false";
        return Convert.ToString(plain, CultureInfo.InvariantCulture);
    }

    private static Dictionary<string, object> ToPlainApexObject(object value, HashSet<object> visiting)
    {
        if (!value.GetType().IsValueType && !visiting.Add(value))
        {
            throw new JSONException("Cannot serialize a circular Apex object graph");
        }

        try
        {
            var dict = new Dictionary<string, object>();
            const BindingFlags flags =
                BindingFlags.Instance |
                BindingFlags.Public |
                BindingFlags.NonPublic |
                BindingFlags.DeclaredOnly;
            for (var type = value.GetType(); type != null && type != typeof(object); type = type.BaseType)
            {
                foreach (var field in type.GetFields(flags))
                {
                    if (field.IsStatic || field.Name.Contains('<', StringComparison.Ordinal)) continue;
                    if (IsTransient(field) || dict.ContainsKey(field.Name)) continue;
                    dict[field.Name] = ToPlain(field.GetValue(value), visiting);
                }

                foreach (var prop in type.GetProperties(flags))
                {
                    if (!prop.CanRead || prop.GetIndexParameters().Length > 0) continue;
                    if (prop.GetMethod == null || prop.GetMethod.IsStatic) continue;
                    if (prop.Name.Contains('<', StringComparison.Ordinal)) continue;
                    if (IsTransient(prop) || dict.ContainsKey(prop.Name)) continue;
                    object propValue;
                    try { propValue = prop.GetValue(value); }
                    catch (Exception) { continue; }
                    dict[prop.Name] = ToPlain(propValue, visiting);
                }
            }

            return dict;
        }
        finally
        {
            if (!value.GetType().IsValueType) visiting.Remove(value);
        }
    }

    private static bool IsTransient(MemberInfo member) =>
        member.GetCustomAttributes(true).Any(attribute =>
        {
            var name = attribute.GetType().Name;
            return name is "Transient" or "TransientAttribute";
        });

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
    private readonly bool pretty;
    private readonly List<Container> stack = new();
    private readonly global::System.Collections.Generic.HashSet<object> visiting = new(global::System.Collections.Generic.ReferenceEqualityComparer.Instance);
    private IJsonNode root;
    private string pendingName;
    private bool closed;

    public JSONGenerator() : this(false) { }

    public JSONGenerator(bool pretty)
    {
        this.pretty = pretty;
    }

    public void close()
    {
        if (closed) return;
        while (stack.Count > 0)
        {
            if (stack[stack.Count - 1].IsObject) writeEndObject();
            else writeEndArray();
        }

        closed = true;
    }

    public bool isClosed() => closed;

    public string getAsString()
    {
        close();
        return root == null ? string.Empty : root.Render(pretty, 0);
    }

    public void writeStartObject()
    {
        EnsureOpen();
        var node = new ObjectNode();
        Attach(node);
        stack.Add(new Container(node, true));
    }

    public void writeEndObject()
    {
        EnsureOpen();
        if (stack.Count == 0 || !stack[stack.Count - 1].IsObject)
        {
            throw new JSONException("Cannot write end of object in the current JSON generator context");
        }

        if (pendingName != null)
        {
            throw new JSONException("Cannot end object while a field name is waiting for a value");
        }

        stack.RemoveAt(stack.Count - 1);
    }

    public void writeStartArray()
    {
        EnsureOpen();
        var node = new ArrayNode();
        Attach(node);
        stack.Add(new Container(node, false));
    }

    public void writeEndArray()
    {
        EnsureOpen();
        if (stack.Count == 0 || stack[stack.Count - 1].IsObject)
        {
            throw new JSONException("Cannot write end of array in the current JSON generator context");
        }

        stack.RemoveAt(stack.Count - 1);
    }

    public void writeFieldName(string name)
    {
        EnsureOpen();
        if (stack.Count == 0 || !stack[stack.Count - 1].IsObject)
        {
            throw new JSONException("Field names can only be written inside a JSON object");
        }

        if (pendingName != null)
        {
            throw new JSONException("Cannot write a field name before the previous field value");
        }

        if (name == null)
        {
            throw new JSONException("Field name cannot be null");
        }

        pendingName = name;
    }

    public void writeString(string value) => WriteRaw(value == null ? "null" : Quote(value));
    public void writeBoolean(bool value) => WriteRaw(value ? "true" : "false");
    public void writeNull() => WriteRaw("null");
    public void writeNumber(int value) => WriteRaw(value.ToString(global::System.Globalization.CultureInfo.InvariantCulture));
    public void writeNumber(long value) => WriteRaw(value.ToString(global::System.Globalization.CultureInfo.InvariantCulture));
    public void writeNumber(double value) => WriteRaw(FormatDouble(value));
    public void writeNumber(decimal value) => WriteRaw(value.ToString(global::System.Globalization.CultureInfo.InvariantCulture));
    public void writeNumber(object value)
    {
        if (value == null)
        {
            writeNull();
            return;
        }

        switch (value)
        {
            case int i: writeNumber(i); break;
            case long l: writeNumber(l); break;
            case short s: writeNumber(s); break;
            case byte b: writeNumber(b); break;
            case decimal d: writeNumber(d); break;
            case double db: writeNumber(db); break;
            case float f: writeNumber((double)f); break;
            default:
                writeNumber(Convert.ToDecimal(value, global::System.Globalization.CultureInfo.InvariantCulture));
                break;
        }
    }

    public void writeDate(Date value) => writeString(value == null ? null : value.format());
    public void writeDateTime(Datetime value) => writeString(value == null ? null : FormatDateTime(value));
    public void writeTime(Time value) => writeString(value == null ? null : value.toString());
    public void writeId(ID value) => writeString(value == null ? null : value.toString());
    public void writeBlob(Blob value) => writeString(value == null ? null : Convert.ToBase64String(value.bytes()));

    public void writeObject(object value)
    {
        EnsureOpen();
        WriteGenerated(value);
    }

    public void writeStringField(string name, string value)
    {
        writeFieldName(name);
        writeString(value);
    }

    public void writeBooleanField(string name, bool value)
    {
        writeFieldName(name);
        writeBoolean(value);
    }

    public void writeNumberField(string name, int value)
    {
        writeFieldName(name);
        writeNumber(value);
    }

    public void writeNumberField(string name, long value)
    {
        writeFieldName(name);
        writeNumber(value);
    }

    public void writeNumberField(string name, double value)
    {
        writeFieldName(name);
        writeNumber(value);
    }

    public void writeNumberField(string name, decimal value)
    {
        writeFieldName(name);
        writeNumber(value);
    }

    public void writeNumberField(string name, object value)
    {
        writeFieldName(name);
        writeNumber(value);
    }

    public void writeNullField(string name)
    {
        writeFieldName(name);
        writeNull();
    }

    public void writeObjectField(string name, object value)
    {
        writeFieldName(name);
        writeObject(value);
    }

    public void writeDateField(string name, Date value)
    {
        writeFieldName(name);
        writeDate(value);
    }

    public void writeDateTimeField(string name, Datetime value)
    {
        writeFieldName(name);
        writeDateTime(value);
    }

    public void writeTimeField(string name, Time value)
    {
        writeFieldName(name);
        writeTime(value);
    }

    public void writeIdField(string name, ID value)
    {
        writeFieldName(name);
        writeId(value);
    }

    public void writeBlobField(string name, Blob value)
    {
        writeFieldName(name);
        writeBlob(value);
    }

    private void WriteGenerated(object value)
    {
        switch (value)
        {
            case null:
                writeNull();
                return;
            case string s:
                writeString(s);
                return;
            case bool b:
                writeBoolean(b);
                return;
            case int or long or short or byte or decimal or double or float:
                writeNumber(value);
                return;
            case Date d:
                writeDate(d);
                return;
            case Datetime dt:
                writeDateTime(dt);
                return;
            case Time t:
                writeTime(t);
                return;
            case ID id:
                writeId(id);
                return;
            case Blob blob:
                writeBlob(blob);
                return;
            case SObject sobj:
                WriteGenerated(JSON.deserializeUntyped(JSON.serialize(sobj)));
                return;
            case Map<string, object> map:
                writeStartObject();
                foreach (var key in map.keySet())
                {
                    writeFieldName(key);
                    WriteGenerated(map.get(key));
                }

                writeEndObject();
                return;
        }

        if (value is global::System.Collections.IDictionary dictionary)
        {
            writeStartObject();
            foreach (global::System.Collections.DictionaryEntry entry in dictionary)
            {
                writeFieldName(Convert.ToString(entry.Key));
                WriteGenerated(entry.Value);
            }

            writeEndObject();
            return;
        }

        if (value is global::System.Collections.IEnumerable enumerable and not string)
        {
            writeStartArray();
            foreach (var item in enumerable)
            {
                WriteGenerated(item);
            }

            writeEndArray();
            return;
        }

        if (!value.GetType().IsValueType)
        {
            if (!visiting.Add(value))
            {
                throw new JSONException("Cannot serialize a circular Apex object graph");
            }
        }

        try
        {
            writeStartObject();
            var seen = new global::System.Collections.Generic.HashSet<string>(StringComparer.Ordinal);
            const global::System.Reflection.BindingFlags flags =
                global::System.Reflection.BindingFlags.Instance |
                global::System.Reflection.BindingFlags.Public |
                global::System.Reflection.BindingFlags.NonPublic;
            foreach (var field in value.GetType().GetFields(flags))
            {
                if (field.IsStatic || field.Name.Contains('<', StringComparison.Ordinal)) continue;
                if (!seen.Add(field.Name)) continue;
                writeFieldName(field.Name);
                WriteGenerated(field.GetValue(value));
            }

            foreach (var prop in value.GetType().GetProperties(flags))
            {
                if (!prop.CanRead || prop.GetIndexParameters().Length > 0) continue;
                if (prop.GetMethod == null || prop.GetMethod.IsStatic) continue;
                if (!seen.Add(prop.Name)) continue;
                object propValue;
                try { propValue = prop.GetValue(value); }
                catch (global::System.Exception) { continue; }
                writeFieldName(prop.Name);
                WriteGenerated(propValue);
            }

            writeEndObject();
        }
        finally
        {
            if (!value.GetType().IsValueType) visiting.Remove(value);
        }
    }

    private void WriteRaw(string raw)
    {
        EnsureOpen();
        Attach(new RawNode(raw));
    }

    private void Attach(IJsonNode node)
    {
        if (stack.Count == 0)
        {
            if (root != null)
            {
                throw new JSONException("JSON generator already has a root value");
            }

            root = node;
            return;
        }

        var current = stack[stack.Count - 1];
        if (current.IsObject)
        {
            if (pendingName == null)
            {
                throw new JSONException("Cannot write a value inside a JSON object without a field name");
            }

            ((ObjectNode)current.Node).Fields.Add((pendingName, node));
            pendingName = null;
            return;
        }

        ((ArrayNode)current.Node).Items.Add(node);
    }

    private void EnsureOpen()
    {
        if (closed)
        {
            throw new JSONException("Cannot write to a closed JSON generator");
        }
    }

    private static string Quote(string value) => JsonSerializer.Serialize(value);

    private static string FormatDouble(double value)
    {
        if (double.IsNaN(value) || double.IsInfinity(value))
        {
            throw new JSONException("Cannot write a non-finite JSON number");
        }

        return value.ToString("G17", global::System.Globalization.CultureInfo.InvariantCulture);
    }

    private static string FormatDateTime(Datetime value) =>
        value.toDateTime().ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", global::System.Globalization.CultureInfo.InvariantCulture);

    private sealed class Container
    {
        public Container(IJsonNode node, bool isObject)
        {
            Node = node;
            IsObject = isObject;
        }

        public bool IsObject { get; }
        public IJsonNode Node { get; }
    }

    private interface IJsonNode
    {
        bool IsScalar { get; }
        string Render(bool pretty, int indent);
    }

    private sealed class RawNode : IJsonNode
    {
        private readonly string raw;
        public RawNode(string raw) { this.raw = raw; }
        public bool IsScalar => true;
        public string Render(bool pretty, int indent) => raw;
    }

    private sealed class ObjectNode : IJsonNode
    {
        public List<(string Name, IJsonNode Value)> Fields { get; } = new();
        public bool IsScalar => false;

        public string Render(bool pretty, int indent)
        {
            if (Fields.Count == 0) return "{}";
            var builder = new global::System.Text.StringBuilder();
            builder.Append('{');
            for (var i = 0; i < Fields.Count; i++)
            {
                if (i > 0) builder.Append(',');
                if (pretty)
                {
                    builder.Append('\n');
                    builder.Append(' ', (indent + 1) * 2);
                }

                builder.Append(Quote(Fields[i].Name));
                builder.Append(pretty ? " : " : ":");
                builder.Append(Fields[i].Value.Render(pretty, indent + 1));
            }

            if (pretty)
            {
                builder.Append('\n');
                builder.Append(' ', indent * 2);
            }

            builder.Append('}');
            return builder.ToString();
        }
    }

    private sealed class ArrayNode : IJsonNode
    {
        public List<IJsonNode> Items { get; } = new();
        public bool IsScalar => false;

        public string Render(bool pretty, int indent)
        {
            if (Items.Count == 0) return "[]";
            var scalarsOnly = pretty && Items.TrueForAll(item => item.IsScalar);
            var builder = new global::System.Text.StringBuilder();
            builder.Append('[');
            if (scalarsOnly) builder.Append(' ');
            for (var i = 0; i < Items.Count; i++)
            {
                if (i > 0) builder.Append(pretty && scalarsOnly ? ", " : ",");
                if (pretty && !scalarsOnly)
                {
                    builder.Append('\n');
                    builder.Append(' ', (indent + 1) * 2);
                }

                builder.Append(Items[i].Render(pretty, indent + 1));
            }

            if (scalarsOnly) builder.Append(' ');
            if (pretty && !scalarsOnly)
            {
                builder.Append('\n');
                builder.Append(' ', indent * 2);
            }

            builder.Append(']');
            return builder.ToString();
        }
    }
}

public static class JSONSupport
{
    public static JSONGenerator createGenerator(bool pretty) => new(pretty);
}
