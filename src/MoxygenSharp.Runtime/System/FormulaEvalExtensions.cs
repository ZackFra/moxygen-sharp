using System.Globalization;
using System.Reflection;
using System.Text.RegularExpressions;
using Clr = global::System;

namespace Apex.System;

public static partial class FormulaEval
{
    public enum FormulaGlobal { CUSTOMMETADATA, LABEL, ORGANIZATION, PERMISSION, PROFILE, SETUP, SYSTEM, USER, USERROLE }

    public partial class FormulaBuilder
    {
        private Clr.Type contextType;
        private HashSet<FormulaGlobal> globals;

        public FormulaBuilder withType(Type contextType)
        {
            var clr = contextType?.clr();
            objectName = null;
            this.contextType = null;
            if (clr != null && typeof(SObject).IsAssignableFrom(clr)) objectName = contextType.getName();
            else this.contextType = clr;
            return this;
        }

        public FormulaBuilder withGlobalVariables(IEnumerable<FormulaGlobal> formulaGlobals)
        {
            globals = formulaGlobals == null ? new HashSet<FormulaGlobal>() : new HashSet<FormulaGlobal>(formulaGlobals);
            return this;
        }

        private FormulaInstance BuildExtended()
        {
            if (objectName == null && contextType == null) throw new FormulaValidationException("Missing required parameter: type");
            if (returnType == null) throw new FormulaValidationException("Missing required parameter: returnType");
            if (string.IsNullOrWhiteSpace(formula)) throw new FormulaValidationException("Missing required parameter: formula");
            if (template && returnType != FormulaReturnType.STRING) throw new FormulaValidationException("Template mode requires the STRING return type.");
            return new FormulaInstance(new FormulaRuntime.Dynamic(formula, returnType.Value, objectName, contextType, globals ?? new HashSet<FormulaGlobal>(), nullAsZero, template));
        }
    }

    public partial class FormulaInstance
    {
        private readonly FormulaRuntime.Dynamic extended;
        internal FormulaInstance(FormulaRuntime.Dynamic extended) { this.extended = extended; }
    }
}

public static partial class FormulaRuntime
{
    // A formula built through Formula.builder(). Each field reference is bound to a flat synthetic input.
    internal sealed class Dynamic
    {
        private static readonly Regex Token = new(
            @"'(?:\\.|[^'\\])*'|""(?:\\.|[^""\\])*""|/\*[\s\S]*?\*/|(?<![\w.$])(?<path>\$?[A-Za-z_][\w$]*(?:\s*\.\s*[A-Za-z_][\w$]*)*)(?![\w$]|\s*\()",
            RegexOptions.Compiled);
        private static readonly Regex Merge = new(@"\{!([^}]*)\}", RegexOptions.Compiled);

        private readonly FormulaEval.FormulaReturnType returnType;
        private readonly string objectName;
        private readonly Clr.Type contextType;
        private readonly HashSet<FormulaEval.FormulaGlobal> allowed;
        private readonly bool zero;
        private readonly Dictionary<string, object> types = new(StringComparer.Ordinal);
        private readonly Dictionary<string, (string Slot, DisplayType Type, Func<object, object> Read)> inputs = new(StringComparer.OrdinalIgnoreCase);
        private readonly global::System.Collections.Generic.List<string> globals = new();
        private readonly global::System.Collections.Generic.List<(string Literal, string Expression)> parts = new();
        private readonly DisplayType display;
        public readonly global::System.Collections.Generic.List<string> Referenced = new();

        public Dynamic(string formula, FormulaEval.FormulaReturnType returnType, string objectName, Clr.Type contextType,
            IEnumerable<FormulaEval.FormulaGlobal> allowed, bool zero, bool template)
        {
            this.returnType = returnType;
            this.objectName = objectName;
            this.contextType = contextType;
            this.allowed = new HashSet<FormulaEval.FormulaGlobal>(allowed);
            this.zero = zero;
            display = returnType switch
            {
                FormulaEval.FormulaReturnType.BOOLEAN => DisplayType.BOOLEAN,
                FormulaEval.FormulaReturnType.DATE => DisplayType.DATE,
                FormulaEval.FormulaReturnType.DATETIME => DisplayType.DATETIME,
                FormulaEval.FormulaReturnType.TIME => DisplayType.TIME,
                FormulaEval.FormulaReturnType.STRING or FormulaEval.FormulaReturnType.ID => DisplayType.STRING,
                _ => DisplayType.DOUBLE
            };

            if (!template) { parts.Add((null, Compile(formula))); return; }
            var at = 0;
            foreach (Match m in Merge.Matches(formula))
            {
                if (m.Index > at) parts.Add((formula.Substring(at, m.Index - at), null));
                parts.Add((null, Compile(m.Groups[1].Value)));
                at = m.Index + m.Length;
            }

            if (at < formula.Length) parts.Add((formula.Substring(at), null));
        }

        private string Compile(string expression)
        {
            var rewritten = Token.Replace(expression, m => m.Groups["path"].Success ? Bind(Regex.Replace(m.Value, @"\s+", "")) : m.Value);
            if (!SformulaHost.TryCompile(rewritten, types, zero, ReturnType(display), null, out _))
                throw InvalidFormula(expression, rewritten, types, zero, display);
            return rewritten;
        }

        private string Bind(string path)
        {
            if (path.ToUpperInvariant() is "TRUE" or "FALSE" or "NULL") return path;
            var segments = path.Split('.');
            if (path[0] == '$')
            {
                if (!Enum.TryParse<FormulaEval.FormulaGlobal>(segments[0].Substring(1), true, out var global) || !allowed.Contains(global))
                    throw new FormulaValidationException("Field " + path + " does not exist. Check spelling.");
                if (global != FormulaEval.FormulaGlobal.CUSTOMMETADATA)
                {
                    var normalized = NormalizeFormula(path, objectName ?? "Account");
                    AddGlobalPathTypes(types, normalized);
                    if (!globals.Contains(normalized)) globals.Add(normalized);
                    return normalized;
                }

                if (segments.Length != 4) throw new FormulaValidationException("Field " + path + " does not exist. Check spelling.");
                var meta = FieldDescribe(segments[1], segments[3]) ?? throw new FormulaValidationException("Field " + path + " does not exist. Check spelling.");
                return Slot(path, null, meta.getType(), _ =>
                {
                    var rows = Database.query("SELECT " + meta.getName() + " FROM " + segments[1] + " WHERE DeveloperName = '" + segments[2] + "' LIMIT 1");
                    return rows.Count == 0 ? null : rows[0].get(meta.getName());
                });
            }

            if (inputs.TryGetValue(path, out var known)) return known.Slot;
            var (type, canonical, read) = Resolve(segments, 0, objectName, contextType, path);
            return Slot(path, canonical, type, read);
        }

        private string Slot(string path, string canonical, DisplayType type, Func<object, object> read)
        {
            if (inputs.TryGetValue(path, out var known)) return known.Slot;
            var slot = "moxygenEval" + inputs.Count;
            inputs[path] = (slot, type, read);
            types[slot] = FlowInputType(type);
            if (canonical != null && !Referenced.Contains(canonical)) Referenced.Add(canonical);
            return slot;
        }

        private static (DisplayType, string, Func<object, object>) Resolve(string[] s, int i, string obj, Clr.Type clr, string path)
        {
            FormulaValidationException Missing() => new("Field " + path + " does not exist. Check spelling.");
            var last = i == s.Length - 1;
            if (obj != null)
            {
                if (last)
                {
                    var field = FieldDescribe(obj, s[i]) ?? throw Missing();
                    var name = field.getName();
                    var calculated = field.isCalculated();
                    return (field.getType(), name, o => o is SObject r ? (calculated ? Read(r, name) : r.GetStoredField(name)) : null);
                }

                if (!TryRelationship(obj, s[i], out var rel, out var targets) || targets.Length == 0) throw Missing();
                foreach (var target in targets)
                {
                    try
                    {
                        var next = Resolve(s, i + 1, target, null, path);
                        return (next.Item1, rel + "." + next.Item2, o => o is SObject r && LoadRelated(r, rel) is { } parent ? next.Item3(parent) : null);
                    }
                    catch (FormulaValidationException) when (target != targets[^1]) { }
                }

                throw Missing();
            }

            if (clr == null) throw Missing();
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.IgnoreCase;
            var f = clr.GetField(s[i], flags);
            var p = f == null ? clr.GetProperty(s[i], flags) : null;
            if (f == null && p == null) throw Missing();
            FormulaVisibility.Require((MemberInfo)f ?? p, path);
            var memberType = f?.FieldType ?? p.PropertyType;
            var memberName = f?.Name ?? p.Name;
            Func<object, object> get = o => o == null ? null : ApexBoxing.Unbox(f != null ? f.GetValue(o) : p.GetValue(o));
            if (last) return (ClrDisplay(memberType), memberName, get);
            var inner = typeof(SObject).IsAssignableFrom(memberType)
                ? Resolve(s, i + 1, memberType == typeof(SObject) ? GuessObject(s, i + 1) ?? throw Missing() : memberType.Name, null, path)
                : Resolve(s, i + 1, null, memberType, path);
            return (inner.Item1, memberName + "." + inner.Item2, o => inner.Item3(get(o)));
        }

        // An untyped SObject member accepts any field that some known object declares.
        private static string GuessObject(string[] s, int i)
        {
            foreach (var type in SchemaCatalog.AllTypes())
            {
                var name = type.ToString();
                if (i == s.Length - 1 ? FieldDescribe(name, s[i]) != null : TryRelationship(name, s[i], out _, out _)) return name;
            }

            return null;
        }

        private static DisplayType ClrDisplay(Clr.Type t)
        {
            t = ApexBoxing.Underlying(t) ?? Nullable.GetUnderlyingType(t) ?? t;
            if (t == typeof(bool)) return DisplayType.BOOLEAN;
            if (t == typeof(int) || t == typeof(long) || t == typeof(decimal) || t == typeof(double)) return DisplayType.DOUBLE;
            if (t == typeof(Date)) return DisplayType.DATE;
            if (t == typeof(Datetime)) return DisplayType.DATETIME;
            if (t == typeof(Time)) return DisplayType.TIME;
            if (t == typeof(ID)) return DisplayType.ID;
            return DisplayType.STRING;
        }

        public object Run(object context)
        {
            if (context != null && (objectName != null && (context is not SObject r || !string.Equals(r.ApiName, objectName, StringComparison.OrdinalIgnoreCase))
                || contextType != null && !contextType.IsInstanceOfType(context)))
                throw new FormulaEvaluationException("The context object does not match the formula type.");

            var values = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var input in inputs.Values) values[input.Slot] = ContextValue(input.Read(context), input.Type);
            foreach (var global in globals) AddGlobalContext(values, global);

            if (parts.Count == 1 && parts[0].Expression != null) return Shape(Eval(parts[0].Expression, values));
            var sb = new StringBuilder();
            foreach (var (literal, expression) in parts) sb.Append(literal ?? (string)Eval(expression, values));
            return sb.ToString();
        }

        private object Eval(string expression, Dictionary<string, object> values)
        {
            var request = new Dictionary<string, object>
            {
                ["formula"] = ApplyRuntimeClock(expression),
                ["blankAsZero"] = zero,
                ["returnType"] = ReturnType(display),
                ["scale"] = null,
                ["inputTypes"] = types,
                ["context"] = values
            };
            SformulaHost.DividedByZero = false;
            SformulaHost.Strict = true;
            try
            {
                if (SformulaHost.TryEvaluate(request, out var raw))
                    return CoerceResult(raw, new FormulaDefinition { ResultType = display });
            }
            catch (Clr.Exception e) { throw new FormulaEvaluationException(e.Message, e); }
            finally { SformulaHost.Strict = false; }
            SformulaHost.CheckDivision();
            throw new FormulaEvaluationException("The formula could not be evaluated.");
        }

        private object Shape(object value)
        {
            if (value == null) return null;
            return returnType switch
            {
                FormulaEval.FormulaReturnType.INTEGER => (int)decimal.Truncate(Convert.ToDecimal(value)),
                FormulaEval.FormulaReturnType.LONG => (long)decimal.Truncate(Convert.ToDecimal(value)),
                FormulaEval.FormulaReturnType.DOUBLE => Convert.ToDouble(value, CultureInfo.InvariantCulture),
                FormulaEval.FormulaReturnType.ID => ID.valueOf(value),
                _ => value
            };
        }
    }
}
