using global::System.Globalization;
using global::System.IO;
using global::System.Security.Cryptography;
using global::System.Text.Json;
using global::System.Text.RegularExpressions;
using Kind = Apex.System.FormulaEval.FormulaReturnType;

namespace Apex.System;

public static partial class Formula
{
    public static FormulaEval.FormulaBuilder builder() => new();
}

public static partial class FormulaEval
{
    public enum FormulaReturnType { ID, INTEGER, LONG, DECIMAL, DOUBLE, BOOLEAN, TIME, DATE, DATETIME, STRING }

    public partial class FormulaBuilder
    {
        private string objectName, formula;
        private FormulaReturnType? returnType;
        private bool template, nullAsZero;

        public FormulaBuilder withType(SObjectType contextType) { objectName = contextType?.getDescribe().getName(); this.contextType = null; return this; }
        public FormulaBuilder withReturnType(FormulaReturnType? type) { returnType = type; return this; }
        public FormulaBuilder withFormula(string formulaText)
        {
            if (string.IsNullOrEmpty(formulaText)) throw new IllegalArgumentException("Formula text cannot be null or empty");
            formula = formulaText;
            return this;
        }
        public FormulaBuilder parseAsTemplate(bool isTemplate) { template = isTemplate; return this; }
        public FormulaBuilder treatNumericNullAsZero(bool treatNullNumberAsZero) { nullAsZero = treatNullNumberAsZero; return this; }

        public FormulaInstance build()
        {
            if ((objectName == null && contextType == null) || returnType == null || formula == null)
                throw new IllegalArgumentException("build() can be called only after all three required methods: withFormula(), withReturnType() and withType() have been called");
            if (template && returnType != FormulaReturnType.STRING) throw new IllegalArgumentException("The only supported return type for template mode is STRING.");
            if (contextType != null || globals != null) return BuildExtended();
            return new FormulaInstance(objectName, formula, returnType.Value, template, nullAsZero);
        }
    }

    public partial class FormulaInstance
    {
        private readonly string objectName;
        private readonly FormulaReturnType returnType;
        private readonly FormulaRuntime.AdHocBody body;

        internal FormulaInstance(string objectName, string formula, FormulaReturnType returnType, bool isTemplate, bool nullAsZero)
        {
            this.objectName = objectName;
            this.returnType = returnType;
            body = new FormulaRuntime.AdHocBody(formula, isTemplate, text => FormulaRuntime.CompileAdHoc(objectName, text, returnType, nullAsZero, isTemplate));
        }

        public Set<string> getReferencedFields() => extended != null ? new(extended.Referenced) : new(body.Parts.SelectMany(p => p.Fields).Where(f => !f.StartsWith('$')).Distinct());

        public object evaluate(object contextObject)
        {
            if (contextObject == null) throw new IllegalArgumentException("evaluate method parameter cannot be null");
            if (extended != null) return extended.Run(contextObject);
            if (contextObject is not SObject record) throw new FormulaEvaluationException("Invalid context object. Expected " + objectName);
            return body.Run(returnType, part => FormulaRuntime.AdHocContext(record, part));
        }
    }
}

public static partial class FormulaRuntime
{
    private static readonly Regex AdHocToken = new(
        @"'(?:\\.|[^'\\])*'|""(?:\\.|[^""\\])*""|/\*[\s\S]*?\*/|(?<![\w.$])(?<path>\$?[A-Za-z_][\w$]*(?:\s*\.\s*[A-Za-z_][\w$]*)*)(?![\w$]|\s*\()",
        RegexOptions.Compiled);

    // One compiled expression of a formula built through Formula.builder().
    internal sealed class AdHoc
    {
        public string Text, Type;
        public string[] Fields;
        public Dictionary<string, object> Request;
    }

    internal sealed class AdHocBody
    {
        private static readonly Regex Merge = new(@"\{!(.*?)\}", RegexOptions.Singleline);
        private readonly string template;
        public readonly global::System.Collections.Generic.List<AdHoc> Parts = new();

        public AdHocBody(string formula, bool isTemplate, Func<string, AdHoc> compile)
        {
            if (!isTemplate) { Parts.Add(compile(formula)); return; }
            template = formula;
            foreach (Match m in Merge.Matches(formula)) Parts.Add(compile(m.Groups[1].Value));
        }

        public object Run(Kind kind, Func<AdHoc, Dictionary<string, object>> context)
        {
            if (template == null) return ShapeAdHoc(RunAdHoc(Parts[0], context(Parts[0]), false), kind);
            var i = 0;
            return Merge.Replace(template, _ =>
            {
                var part = Parts[i++];
                return (string)RunAdHoc(part, context(part), true) ?? "null";
            });
        }
    }

    private static string AdHocType(Kind kind) => kind switch
    {
        Kind.BOOLEAN => "boolean",
        Kind.DATE => "date",
        Kind.DATETIME => "datetime",
        Kind.TIME => "time",
        Kind.STRING or Kind.ID => "string",
        _ => "number"
    };

    internal static AdHoc CompileAdHoc(string objectName, string text, Kind kind, bool zero, bool template)
    {
        foreach (Match m in AdHocToken.Matches(text))
        {
            var path = m.Groups["path"].Value;
            if (path.StartsWith('$') && !path.StartsWith("$RecordType.", StringComparison.OrdinalIgnoreCase))
                throw new FormulaValidationException("Field " + Regex.Replace(path, @"\s+", "") + " does not exist. Check spelling.");
        }

        var formula = NormalizeFormula(text, objectName);
        var all = BuildInputTypes(objectName, formula);
        var types = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (Match m in AdHocToken.Matches(formula))
        {
            if (!m.Groups["path"].Success) continue;
            var parts = Regex.Replace(m.Value, @"\s+", "").Split('.');
            if (!all.TryGetValue(parts[0], out var type)) continue;
            types[parts[0]] = type;
            NameAdHocId(all, objectName, parts);
        }

        return CompileAdHoc(text, formula, types, null, kind, zero, template);
    }

    // TEXT() of an Id names the object the Id points to.
    private static void NameAdHocId(Dictionary<string, object> types, string owner, string[] parts)
    {
        for (var i = 0; i < parts.Length && types != null; i++)
        {
            if (!types.TryGetValue(parts[i], out var entry) || entry is not Dictionary<string, object> type) return;
            if (i < parts.Length - 1)
            {
                owner = type.TryGetValue("sobject", out var o) ? o as string : null;
                types = type.TryGetValue("properties", out var p) ? p as Dictionary<string, object> : null;
            }
            else if (owner != null && type["type"] is "id")
            {
                var target = parts[i] == "Id" ? owner : FieldDescribe(owner, parts[i])?.getReferenceTo()?.FirstOrDefault()?.ToString();
                if (target != null) type["feId"] = "Lookup(" + target + ")";
            }
        }
    }

    private static AdHoc CompileAdHoc(string text, string formula, Dictionary<string, object> types, Dictionary<string, string> names, Kind kind, bool zero, bool template)
    {
        var request = new Dictionary<string, object>
        {
            ["formula"] = formula,
            ["inputTypes"] = types,
            ["blankAsZero"] = zero,
            ["returnType"] = template ? null : AdHocType(kind),
            ["template"] = template,
            ["names"] = names
        };
        using var doc = SformulaHost.InvokeFormulaEval("feCompile", request) ?? throw new FormulaValidationException("Invalid formula: " + text);
        var root = doc.RootElement;
        if (!root.GetProperty("ok").GetBoolean())
        {
            var error = root.GetProperty("error").GetString() ?? "Invalid formula: " + text;
            if (error.StartsWith("$result:", StringComparison.Ordinal))
            {
                var got = error.Substring(8) switch
                {
                    "number" => "Number", "string" => "Text", "boolean" => "Boolean", "date" => "Date",
                    "datetime" => "Date/Time", "time" => "Time", var other => other
                };
                var want = kind.ToString();
                error = $"Formula result is data type ({got}), incompatible with expected data type ({want[0]}{want.Substring(1).ToLowerInvariant()}).";
            }
            else if (error.StartsWith("Unknown function ", StringComparison.Ordinal))
            {
                // The compiler sees upper-cased names; the message keeps the caller's spelling.
                var name = error.Substring(17, error.IndexOf('.') - 17);
                var written = Regex.Match(text, @"(?<![\w$])" + Regex.Escape(name) + @"(?=\s*\()", RegexOptions.IgnoreCase);
                if (written.Success) error = "Unknown function " + written.Value + ". Check spelling.";
            }

            throw new FormulaValidationException(error);
        }

        return new AdHoc
        {
            Text = text,
            Type = root.GetProperty("type").GetString(),
            Fields = root.GetProperty("fields").EnumerateArray().Select(f => f.GetString()).Distinct(StringComparer.Ordinal).ToArray(),
            Request = request
        };
    }

    internal static Dictionary<string, object> AdHocContext(SObject record, AdHoc part) =>
        BuildContext(record, new FormulaDefinition { ObjectName = record.ApiName, ReferencedFields = part.Fields });

    private static object RunAdHoc(AdHoc part, Dictionary<string, object> context, bool template)
    {
        var request = new Dictionary<string, object>(part.Request)
        {
            ["formula"] = ApplyRuntimeClock((string)part.Request["formula"]),
            ["context"] = context,
            ["clock"] = DateTime.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss.fff", CultureInfo.InvariantCulture)
        };
        using var doc = SformulaHost.InvokeFormulaEval("feEvaluate", request) ?? throw new FormulaEvaluationException("Could not evaluate formula: " + part.Text);
        var root = doc.RootElement;
        if (!root.GetProperty("ok").GetBoolean())
        {
            var error = root.GetProperty("error").GetString() ?? "";
            if (error == "moxygen-division-by-zero") throw new FormulaEvaluationException("Division by zero");
            if (error.StartsWith("fe-handled:", StringComparison.Ordinal)) throw new HandledException(error.Substring(11));
            throw new FormulaEvaluationException("Could not evaluate formula: " + part.Text);
        }

        var value = root.GetProperty("value");
        if (value.ValueKind == JsonValueKind.Null) return null;
        switch (part.Type)
        {
            case "number":
                return template ? value.GetProperty("full").GetString() : decimal.Parse(value.GetProperty("n").GetString(), NumberStyles.Number, CultureInfo.InvariantCulture);
            case "boolean":
                return template ? (value.GetBoolean() ? "true" : "false") : value.GetBoolean();
            case "date":
                var date = (Date)AsDate(value.GetString());
                return template ? date.toDateTime().ToString("M/d/yyyy", CultureInfo.InvariantCulture) : date;
            case "datetime":
                var stamp = (Datetime)AsDatetime(value.GetString());
                return template ? UserClock.ToLocal(stamp.toDateTime()).ToString("M/d/yyyy, h:mm tt", CultureInfo.InvariantCulture) : stamp;
            case "time":
                return template ? value.GetString() : AsTime(value.GetString());
            default:
                return value.GetString();
        }
    }

    private static object ShapeAdHoc(object value, Kind kind)
    {
        if (value == null) return null;
        return kind switch
        {
            Kind.INTEGER => (int)decimal.Truncate((decimal)value),
            Kind.LONG => (long)decimal.Truncate((decimal)value),
            Kind.DOUBLE => (double)(decimal)value,
            Kind.ID => string.IsNullOrEmpty(value.ToString()) ? null : ID.valueOf(value.ToString()),
            _ => value
        };
    }
}

internal static partial class SformulaHost
{
    internal static JsonDocument InvokeFormulaEval(string method, Dictionary<string, object> request) =>
        TryInvoke(method, JsonSerializer.Serialize(request), out var document) ? document : null;

    private static void RegisterFormulaEval(Jint.Engine created)
    {
        created.SetValue("moxygenUuid", new Func<string>(() => Guid.NewGuid().ToString()));
        created.SetValue("moxygenFeRegex", new Func<string, string, int>((text, pattern) =>
        {
            try { return FormulaRuntime.MatchesValidationRegex(text, pattern) ? 1 : 0; }
            catch (global::System.Exception) { return -1; }
        }));
        created.SetValue("moxygenBase64", new Func<string, string>(text =>
        {
            try { return Convert.ToBase64String(Convert.FromBase64String(text)); }
            catch (FormatException) { return ""; }
        }));
        created.SetValue("moxygenHash", new Func<string, string, string>((algorithm, data) =>
        {
            var bytes = Convert.FromBase64String(data);
            var hash = algorithm.ToUpperInvariant().Replace("-", "") switch
            {
                "MD5" => MD5.HashData(bytes),
                "SHA1" => SHA1.HashData(bytes),
                "SHA256" => SHA256.HashData(bytes),
                "SHA512" => SHA512.HashData(bytes),
                _ => null
            };
            return hash == null ? "" : Convert.ToBase64String(hash);
        }));
        using var reader = new StreamReader(typeof(SformulaHost).Assembly.GetManifestResourceStream("formula-eval.js"));
        created.Execute(reader.ReadToEnd());
    }
}
