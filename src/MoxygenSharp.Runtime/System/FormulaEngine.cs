using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using Jint;

namespace Apex.System;

internal sealed class FormulaDefinition
{
    public string ObjectName { get; init; }
    public string FieldName { get; init; }
    public string Formula { get; init; }
    public DisplayType ResultType { get; init; }
    public bool TreatBlanksAsZero { get; init; }
    public int Scale { get; init; }
    public string[] ReferencedFields { get; init; }
    public bool Supported { get; init; }
}

internal readonly struct FormulaEvaluation
{
    public bool Supported { get; init; }
    public object Value { get; init; }

    public static FormulaEvaluation Unsupported => new() { Supported = false, Value = null };
    public static FormulaEvaluation Result(object value) => new() { Supported = true, Value = value };
}

public static class FormulaRuntime
{
    [ThreadStatic]
    private static HashSet<string> evaluating;

    public static bool IsCalculated(string objectName, string fieldName) =>
        Describe(objectName, fieldName)?.isCalculated() == true;

    public static object Read(SObject record, string fieldName)
    {
        if (record == null || string.IsNullOrWhiteSpace(fieldName))
        {
            return null;
        }

        var definition = Definition(record.ApiName, fieldName);
        if (definition == null)
        {
            return record.GetStoredField(fieldName);
        }

        if (record.isSet(fieldName) && MissingReferencedInputs(record, definition))
        {
            return record.GetStoredField(fieldName);
        }

        var evaluation = Evaluate(record, definition);
        if (!evaluation.Supported)
        {
            return record.isSet(fieldName) ? record.GetStoredField(fieldName) : null;
        }

        return evaluation.Value;
    }

    public static void Apply(List<SObject> rows)
    {
        if (rows == null)
        {
            return;
        }

        foreach (var row in rows)
        {
            Apply(row);
        }
    }

    public static void Apply(SObject row)
    {
        if (row == null)
        {
            return;
        }

        var source = row;
        if (row.Id != null)
        {
            source = LocalDatabase.GetById(row.Id) ?? row;
        }

        var fields = row.getSObjectType()?.getDescribe()?.fields?.getMap();
        if (fields == null)
        {
            return;
        }

        foreach (var name in fields.keySet())
        {
            var describe = fields.get(name)?.getDescribe();
            if (describe?.isCalculated() != true)
            {
                continue;
            }

            var definition = Definition(row.ApiName, describe.getName());
            if (definition == null)
            {
                continue;
            }

            var evaluation = Evaluate(source, definition);
            if (evaluation.Supported)
            {
                row.put(describe.getName(), evaluation.Value);
            }
        }
    }

    internal static FormulaEvaluation Evaluate(SObject record, FormulaDefinition definition)
    {
        if (record == null || definition == null || !definition.Supported)
        {
            return FormulaEvaluation.Unsupported;
        }

        evaluating ??= new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var key = record.GetHashCode() + ":" + definition.ObjectName + "." + definition.FieldName;
        if (!evaluating.Add(key))
        {
            return FormulaEvaluation.Unsupported;
        }

        try
        {
            var request = BuildRequest(record, definition);
            if (!SformulaHost.TryEvaluate(request, out var raw))
            {
                return FormulaEvaluation.Unsupported;
            }

            return FormulaEvaluation.Result(CoerceResult(raw, definition));
        }
        catch (Exception)
        {
            return FormulaEvaluation.Unsupported;
        }
        finally
        {
            evaluating.Remove(key);
        }
    }

    private static bool MissingReferencedInputs(SObject record, FormulaDefinition definition)
    {
        foreach (var referenced in definition.ReferencedFields ?? Array.Empty<string>())
        {
            var fieldName = referenced.Contains('.') ? referenced.Substring(0, referenced.IndexOf('.')) : referenced;
            if (!record.isSet(fieldName))
            {
                return true;
            }
        }

        return false;
    }

    private static FormulaDefinition Definition(string objectName, string fieldName)
    {
        var describe = Describe(objectName, fieldName);
        if (describe?.isCalculated() != true)
        {
            return null;
        }

        var formula = NormalizeFormula(describe.getCalculatedFormula(), objectName);
        var compiled = SformulaHost.TryCompile(formula, BuildInputTypes(objectName), describe.isFormulaTreatNullNumberAsZero(), ReturnType(describe.getType()), ScaleOption(describe.getScale()), out var fields);
        return new FormulaDefinition
        {
            ObjectName = objectName,
            FieldName = fieldName,
            Formula = formula,
            ResultType = describe.getType(),
            TreatBlanksAsZero = describe.isFormulaTreatNullNumberAsZero(),
            Scale = describe.getScale(),
            ReferencedFields = fields,
            Supported = compiled
        };
    }

    private static DescribeFieldResult Describe(string objectName, string fieldName)
    {
        if (string.IsNullOrWhiteSpace(objectName) || string.IsNullOrWhiteSpace(fieldName))
        {
            return null;
        }

        return SchemaCatalog.GetType(objectName)?.getDescribe()?.fields?.getMap()?.get(fieldName)?.getDescribe();
    }

    private static Dictionary<string, object> BuildInputTypes(string objectName)
    {
        var types = new Dictionary<string, object>(StringComparer.Ordinal);
        var fields = SchemaCatalog.GetType(objectName)?.getDescribe()?.fields?.getMap();
        if (fields == null)
        {
            return types;
        }

        foreach (var name in fields.keySet())
        {
            var describe = fields.get(name)?.getDescribe();
            if (describe == null)
            {
                continue;
            }

            types[describe.getName()] = FieldType(describe);
        }

        return types;
    }

    private static Dictionary<string, object> FieldType(DescribeFieldResult describe)
    {
        return describe.getType() switch
        {
            DisplayType.BOOLEAN => new Dictionary<string, object> { ["type"] = "boolean" },
            DisplayType.DOUBLE or DisplayType.INTEGER or DisplayType.LONG => new Dictionary<string, object>
            {
                ["type"] = "number",
                ["precision"] = describe.getPrecision(),
                ["scale"] = describe.getScale()
            },
            DisplayType.CURRENCY => new Dictionary<string, object>
            {
                ["type"] = "currency",
                ["precision"] = describe.getPrecision(),
                ["scale"] = describe.getScale()
            },
            DisplayType.PERCENT => new Dictionary<string, object>
            {
                ["type"] = "percent",
                ["precision"] = describe.getPrecision(),
                ["scale"] = describe.getScale()
            },
            DisplayType.DATE => new Dictionary<string, object> { ["type"] = "date" },
            DisplayType.DATETIME => new Dictionary<string, object> { ["type"] = "datetime" },
            DisplayType.TIME => new Dictionary<string, object> { ["type"] = "time" },
            DisplayType.ID or DisplayType.REFERENCE => new Dictionary<string, object> { ["type"] = "id" },
            DisplayType.PICKLIST => new Dictionary<string, object> { ["type"] = "picklist" },
            DisplayType.MULTIPICKLIST => new Dictionary<string, object> { ["type"] = "multipicklist" },
            _ => new Dictionary<string, object> { ["type"] = "string" }
        };
    }

    private static object BuildRequest(SObject record, FormulaDefinition definition)
    {
        return new Dictionary<string, object>
        {
            ["formula"] = definition.Formula,
            ["blankAsZero"] = definition.TreatBlanksAsZero,
            ["returnType"] = ReturnType(definition.ResultType),
            ["scale"] = ScaleOption(definition.Scale),
            ["inputTypes"] = BuildInputTypes(definition.ObjectName),
            ["context"] = BuildContext(record, definition)
        };
    }

    private static Dictionary<string, object> BuildContext(SObject record, FormulaDefinition definition)
    {
        var context = new Dictionary<string, object>(StringComparer.Ordinal);
        var fields = SchemaCatalog.GetType(record.ApiName)?.getDescribe()?.fields?.getMap();
        if (fields == null)
        {
            return context;
        }

        foreach (var referenced in definition.ReferencedFields ?? Array.Empty<string>())
        {
            if (referenced.Contains('.'))
            {
                continue;
            }

            var describe = fields.get(referenced)?.getDescribe();
            if (describe == null)
            {
                continue;
            }

            var raw = describe.isCalculated()
                ? FormulaRuntime.Read(record, describe.getName())
                : record.GetStoredField(describe.getName());
            context[describe.getName()] = ContextValue(raw, describe.getType());
        }

        return context;
    }

    private static object ContextValue(object raw, DisplayType type)
    {
        if (raw == null)
        {
            return null;
        }

        if (raw is bool flag)
        {
            return flag;
        }

        if (raw is decimal or int or long or double or float)
        {
            return Convert.ToDecimal(raw, CultureInfo.InvariantCulture);
        }

        if (raw is ID id)
        {
            return id.ToString();
        }

        if (raw is Date date)
        {
            return date.format();
        }

        if (raw is Datetime datetime)
        {
            return datetime.formatGmt("yyyy-MM-dd'T'HH:mm:ss'Z'");
        }

        if (type is DisplayType.DOUBLE or DisplayType.CURRENCY or DisplayType.PERCENT or DisplayType.INTEGER or DisplayType.LONG)
        {
            var text = Convert.ToString(raw, CultureInfo.InvariantCulture);
            if (decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out var number))
            {
                return number;
            }
        }

        if (type == DisplayType.BOOLEAN && bool.TryParse(Convert.ToString(raw, CultureInfo.InvariantCulture), out var parsedFlag))
        {
            return parsedFlag;
        }

        return Convert.ToString(raw, CultureInfo.InvariantCulture);
    }

    private static string NormalizeFormula(string formula, string objectName)
    {
        if (string.IsNullOrEmpty(formula))
        {
            return formula;
        }

        var fields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var map = SchemaCatalog.GetType(objectName)?.getDescribe()?.fields?.getMap();
        if (map != null)
        {
            foreach (var name in map.keySet())
            {
                var describe = map.get(name)?.getDescribe();
                if (describe?.getName() != null)
                {
                    fields[describe.getName()] = describe.getName();
                }
            }
        }

        var output = new global::System.Text.StringBuilder(formula.Length);
        var index = 0;
        while (index < formula.Length)
        {
            var current = formula[index];
            if (current == '"' || current == '\'')
            {
                output.Append(current);
                index++;
                while (index < formula.Length)
                {
                    output.Append(formula[index]);
                    if (formula[index] == '\\' && index + 1 < formula.Length)
                    {
                        index++;
                        output.Append(formula[index]);
                        index++;
                        continue;
                    }

                    if (formula[index] == current)
                    {
                        index++;
                        break;
                    }

                    index++;
                }

                continue;
            }

            if (current == '/' && index + 1 < formula.Length && formula[index + 1] == '*')
            {
                output.Append(current);
                index++;
                while (index < formula.Length)
                {
                    output.Append(formula[index]);
                    if (formula[index] == '*' && index + 1 < formula.Length && formula[index + 1] == '/')
                    {
                        index++;
                        output.Append(formula[index]);
                        index++;
                        break;
                    }

                    index++;
                }

                continue;
            }

            if (IsFormulaIdentifierStart(current))
            {
                var start = index;
                index++;
                while (index < formula.Length && IsFormulaIdentifierPart(formula[index]))
                {
                    index++;
                }

                var identifier = formula.Substring(start, index - start);
                var lookahead = index;
                while (lookahead < formula.Length && char.IsWhiteSpace(formula[lookahead]))
                {
                    lookahead++;
                }

                if (lookahead < formula.Length && formula[lookahead] == '(')
                {
                    output.Append(identifier.ToUpperInvariant());
                }
                else if (string.Equals(identifier, "TRUE", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(identifier, "FALSE", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(identifier, "NULL", StringComparison.OrdinalIgnoreCase))
                {
                    output.Append(identifier.ToUpperInvariant());
                }
                else if (fields.TryGetValue(identifier, out var canonical))
                {
                    output.Append(canonical);
                }
                else
                {
                    output.Append(identifier);
                }

                continue;
            }

            output.Append(current);
            index++;
        }

        return output.ToString();
    }

    private static bool IsFormulaIdentifierStart(char value) =>
        char.IsLetter(value) || value == '_' || value == '$';

    private static bool IsFormulaIdentifierPart(char value) =>
        char.IsLetterOrDigit(value) || value == '_' || value == '$';

    private static string ReturnType(DisplayType type) => type switch
    {
        DisplayType.BOOLEAN => "boolean",
        DisplayType.DOUBLE or DisplayType.INTEGER or DisplayType.LONG => "number",
        DisplayType.CURRENCY => "currency",
        DisplayType.PERCENT => "percent",
        DisplayType.DATE => "date",
        DisplayType.DATETIME => "datetime",
        DisplayType.TIME => "time",
        _ => "string"
    };

    private static object ScaleOption(int scale) => scale > 0 ? scale : null;

    private static object CoerceResult(object value, FormulaDefinition definition)
    {
        if (value == null)
        {
            return null;
        }

        return definition.ResultType switch
        {
            DisplayType.BOOLEAN => AsBool(value),
            DisplayType.DOUBLE or DisplayType.CURRENCY or DisplayType.PERCENT or DisplayType.INTEGER or DisplayType.LONG => AsNumber(value, definition),
            DisplayType.DATE => AsDate(value),
            DisplayType.DATETIME => AsDatetime(value),
            _ => AsText(value)
        };
    }

    private static object AsNumber(object value, FormulaDefinition definition)
    {
        decimal number;
        if (value is decimal already)
        {
            number = already;
        }
        else if (value is bool flag)
        {
            number = flag ? 1 : 0;
        }
        else if (!decimal.TryParse(Convert.ToString(value, CultureInfo.InvariantCulture), NumberStyles.Number, CultureInfo.InvariantCulture, out number))
        {
            throw new InvalidOperationException("Formula result is not numeric.");
        }

        if (definition.Scale > 0)
        {
            number = global::System.Math.Round(number, definition.Scale, global::System.MidpointRounding.AwayFromZero);
        }

        return number;
    }

    private static object AsBool(object value) => value switch
    {
        bool flag => flag,
        decimal number => number != 0,
        int integer => integer != 0,
        string text => !string.IsNullOrEmpty(text) && !string.Equals(text, "false", StringComparison.OrdinalIgnoreCase),
        _ => false
    };

    private static object AsText(object value) => value switch
    {
        string text => text,
        bool flag => flag ? "true" : "false",
        decimal number => number.ToString("0.############################", CultureInfo.InvariantCulture),
        _ => Convert.ToString(value, CultureInfo.InvariantCulture)
    };

    private static object AsDate(object value)
    {
        var text = Convert.ToString(value, CultureInfo.InvariantCulture);
        return string.IsNullOrWhiteSpace(text) ? null : Date.valueOf(text);
    }

    private static object AsDatetime(object value)
    {
        var text = Convert.ToString(value, CultureInfo.InvariantCulture);
        return string.IsNullOrWhiteSpace(text) ? null : Datetime.valueOf(text);
    }
}

internal static class SformulaHost
{
    private static readonly object Gate = new();
    private static Engine engine;
    private static bool resolverRegistered;

    public static bool TryCompile(string formula, Dictionary<string, object> inputTypes, bool blankAsZero, string returnType, object scale, out string[] fields)
    {
        fields = Array.Empty<string>();
        var payload = JsonSerializer.Serialize(new Dictionary<string, object>
        {
            ["formula"] = formula,
            ["inputTypes"] = inputTypes,
            ["blankAsZero"] = blankAsZero,
            ["returnType"] = returnType,
            ["scale"] = scale
        });

        if (!TryInvoke("moxygenCompile", payload, out var document))
        {
            return false;
        }

        using (document)
        {
            if (!document.RootElement.GetProperty("ok").GetBoolean())
            {
                return false;
            }

            if (document.RootElement.TryGetProperty("fields", out var fieldElement) && fieldElement.ValueKind == JsonValueKind.Array)
            {
                fields = fieldElement.EnumerateArray().Select(item => item.GetString()).Where(item => !string.IsNullOrWhiteSpace(item)).Distinct(StringComparer.Ordinal).ToArray();
            }

            return true;
        }
    }

    public static bool TryEvaluate(object request, out object value)
    {
        value = null;
        var payload = JsonSerializer.Serialize(request);
        if (!TryInvoke("moxygenEvaluate", payload, out var document))
        {
            return false;
        }

        using (document)
        {
            if (!document.RootElement.GetProperty("ok").GetBoolean())
            {
                return false;
            }

            value = ReadJson(document.RootElement.GetProperty("value"));
            return true;
        }
    }

    private static bool TryInvoke(string method, string payload, out JsonDocument document)
    {
        document = null;
        try
        {
            lock (Gate)
            {
                EnsureEngine();
                var json = engine.Invoke(method, payload).AsString();
                document = JsonDocument.Parse(json);
                return true;
            }
        }
        catch (Exception)
        {
            document?.Dispose();
            document = null;
            return false;
        }
    }

    private static void EnsureEngine()
    {
        if (engine != null)
        {
            return;
        }

        RegisterResolver();
        var created = new Engine();
        created.Execute(ReadBundle());
        created.Execute(@"
function moxygenOptions(req) {
  var options = {
    inputTypes: req.inputTypes || {},
    blankAsZero: !!req.blankAsZero
  };
  if (req.returnType) {
    options.returnType = req.returnType;
  }
  if (typeof req.scale === 'number') {
    options.scale = req.scale;
  }
  return options;
}
function moxygenCompile(payload) {
  var req = JSON.parse(payload);
  try {
    var compiled = sformula.parseSync(req.formula, moxygenOptions(req));
    return JSON.stringify({
      ok: true,
      fields: (compiled.compiled && compiled.compiled.fields) || []
    });
  } catch (err) {
    return JSON.stringify({
      ok: false,
      error: String(err && err.message ? err.message : err)
    });
  }
}
function moxygenEvaluate(payload) {
  var req = JSON.parse(payload);
  try {
    var compiled = sformula.parseSync(req.formula, moxygenOptions(req));
    var value = compiled.evaluate(req.context || {});
    if (value instanceof Date) {
      value = value.toISOString();
    }
    return JSON.stringify({
      ok: true,
      value: value === undefined ? null : value,
      fields: (compiled.compiled && compiled.compiled.fields) || []
    });
  } catch (err) {
    return JSON.stringify({
      ok: false,
      error: String(err && err.message ? err.message : err)
    });
  }
}
");
        engine = created;
    }

    private static string ReadBundle()
    {
        var assembly = typeof(SformulaHost).Assembly;
        using var stream = assembly.GetManifestResourceStream("sformula.js")
            ?? throw new InvalidOperationException("The vendored sformula bundle is missing from the runtime assembly.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    private static object ReadJson(JsonElement element) => element.ValueKind switch
    {
        JsonValueKind.Null or JsonValueKind.Undefined => null,
        JsonValueKind.True => true,
        JsonValueKind.False => false,
        JsonValueKind.Number => decimal.Parse(element.GetRawText(), NumberStyles.Number, CultureInfo.InvariantCulture),
        JsonValueKind.String => element.GetString(),
        _ => element.GetRawText()
    };

    private static void RegisterResolver()
    {
        if (resolverRegistered)
        {
            return;
        }

        resolverRegistered = true;
        AppDomain.CurrentDomain.AssemblyResolve += (_, args) =>
        {
            var name = new AssemblyName(args.Name).Name + ".dll";
            var directory = Path.GetDirectoryName(typeof(SformulaHost).Assembly.Location);
            if (string.IsNullOrWhiteSpace(directory))
            {
                return null;
            }

            var path = Path.Combine(directory, name);
            return File.Exists(path) ? Assembly.LoadFrom(path) : null;
        };
    }
}
