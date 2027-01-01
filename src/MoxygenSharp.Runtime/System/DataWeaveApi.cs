using System.Globalization;
using System.Text.RegularExpressions;
using Clr = global::System;
using DwList = System.Collections.Generic.List<object>;
using DwObj = Apex.System.DataWeaveObject;

namespace Apex.System;

public class DataWeaveScriptException : Exception
{
    public DataWeaveScriptException() { }
    public DataWeaveScriptException(string message) : base(message) { }
    public DataWeaveScriptException(Clr.Exception inner) : base(inner) { }
    public DataWeaveScriptException(string message, Clr.Exception inner) : base(message, inner) { }
}

public static class DataWeave
{
    private static readonly Dictionary<string, string> Scripts = new(StringComparer.OrdinalIgnoreCase);

    public static void Register(string name, string source) => Scripts[name] = source;

    public class Script
    {
        private readonly string name;

        protected Script(string name) { this.name = name; }

        public static Script createScript(string scriptName) =>
            scriptName != null && Scripts.ContainsKey(scriptName) ? new Script(scriptName)
                : throw new DataWeaveScriptException("DataWeave script not found: " + scriptName);

        public static Script createScript(string namespaceName, string scriptName) =>
            createScript(string.IsNullOrEmpty(namespaceName) ? scriptName : namespaceName + "__" + scriptName);

        public Result execute(Map<string, object> parameters)
        {
            if (!Scripts.TryGetValue(name, out var source)) throw new DataWeaveScriptException("DataWeave script not found: " + name);
            try { return DataWeaveSubset.Run(source, parameters ?? new Map<string, object>()); }
            catch (DataWeaveScriptException) { throw; }
            catch (Clr.Exception e) { throw new DataWeaveScriptException(e.Message, e); }
        }
    }

    public class Result
    {
        private readonly object value;
        private readonly string text;
        internal Result(object value, string text) { this.value = value; this.text = text; }
        public object getValue() => value;
        public string getValueAsString() => text;
    }
}

// An ordered object that keeps repeated keys, which XML output needs.
internal sealed class DataWeaveObject : IEnumerable<KeyValuePair<string, object>>
{
    public readonly global::System.Collections.Generic.List<(string Key, object Value, DataWeaveObject Attrs)> Entries = new();
    public bool IgnoreCase;
    public int Count => Entries.Count;
    public IEnumerable<string> Keys => Entries.Select(e => e.Key).Distinct();
    public object this[string key] { set => Entries.Add((key, value, null)); }
    public bool TryGetValue(string key, out object value)
    {
        foreach (var e in Entries) if (e.Key == key) { value = e.Value; return true; }
        if (IgnoreCase) foreach (var e in Entries) if (string.Equals(e.Key, key, StringComparison.OrdinalIgnoreCase)) { value = e.Value; return true; }
        value = null;
        return false;
    }
    public IEnumerator<KeyValuePair<string, object>> GetEnumerator() => Entries.Select(e => new KeyValuePair<string, object>(e.Key, e.Value)).GetEnumerator();
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}

// A small DataWeave subset: JSON and CSV inputs, literals, selectors, operators, map, filter and a few functions.
internal sealed class DataWeaveSubset
{
    private sealed class Scope
    {
        public Scope Outer;
        public readonly DwObj Vars = new();
        public bool TryGet(string n, out object v)
        {
            for (var s = this; s != null; s = s.Outer) if (s.Vars.TryGetValue(n, out v)) return true;
            v = null;
            return false;
        }
    }

    private sealed class Lambda
    {
        public string[] Params;
        public Func<Scope, object> Body;
        public Scope Env;
        public object Call(params object[] args)
        {
            var s = new Scope { Outer = Env };
            s.Vars["$"] = args.Length > 0 ? args[0] : null;
            s.Vars["$$"] = args.Length > 1 ? args[1] : null;
            s.Vars["$$$"] = args.Length > 2 ? args[2] : null;
            for (var i = 0; i < Params.Length && i < args.Length; i++) s.Vars[Params[i]] = args[i];
            return Body(s);
        }
    }

    private static readonly Regex Lexer = new(@"\G(?:(?<ws>\s+|//[^\n]*|/\*[\s\S]*?\*/)|(?<str>""(?:\\.|[^""\\])*""|'(?:\\.|[^'\\])*')|(?<num>\d+(?:\.\d+)?)|(?<id>\$\$\$|\$\$|[A-Za-z_$][\w]*)|(?<op>->|>>|::|@|==|!=|<=|>=|=|\+\+|[{}()\[\],.:+\-*/<>]))", RegexOptions.Compiled);
    private readonly global::System.Collections.Generic.List<(string Kind, string Text)> toks = new();
    private int pos;

    public static DataWeave.Result Run(string source, Map<string, object> parameters)
    {
        var split = Regex.Match(source, @"(?m)^\s*---");
        var header = split.Success ? source.Substring(0, split.Index) : "";
        var body = split.Success ? source.Substring(split.Index + split.Length) : source;
        header = Regex.Replace(header, @"//[^\n]*", "");
        var scope = new Scope();
        var inputs = new Dictionary<string, (string Mime, char Sep)>();
        var output = "application/dw";
        var indent = true;
        foreach (var raw in Regex.Split(header, @"(?m)^(?=\s*(?:%dw|input|output|import|fun|var)\b)"))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line.StartsWith("%dw")) continue;
            var w = line.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            if (w[0] == "import" && w.Length >= 2) continue;
            if (w[0] == "fun" && w.Length >= 2)
            {
                var def = new DataWeaveSubset();
                def.Lex(line.Substring(3));
                def.Define(scope);
                continue;
            }
            if (w[0] == "var" && w.Length >= 2)
            {
                var def = new DataWeaveSubset();
                def.Lex(line.Substring(3));
                var name = def.toks[def.pos++].Text;
                def.SkipType();
                def.Need("=");
                scope.Vars[name] = def.Whole()(scope);
                continue;
            }
            if (w[0] == "input" && w.Length >= 3)
            {
                var sep = Regex.Match(line, @"separator\s*=\s*['""](.)['""]");
                inputs[w[1]] = (w[2], sep.Success ? sep.Groups[1].Value[0] : ',');
            }
            else if (w[0] == "output" && w.Length >= 2)
            {
                output = w[1];
                indent = !Regex.IsMatch(line, @"indent\s*=\s*false");
            }
            else throw new DataWeaveScriptException("Unsupported DataWeave directive: " + line);
        }

        if (output is not ("application/dw" or "application/json" or "application/apex" or "application/java" or "text/plain" or "application/csv" or "application/xml"))
            throw new DataWeaveScriptException("Unknown content type `" + output + "`");

        foreach (var pair in parameters)
        {
            var (mime, sep) = inputs.TryGetValue(pair.Key, out var spec) ? spec : ("application/java", ',');
            var value = pair.Value is Blob b ? b.toString() : pair.Value;
            scope.Vars[pair.Key] = mime switch
            {
                "application/json" => Plain(JSON.deserializeUntyped(Convert.ToString(value))),
                "application/csv" => Csv(Convert.ToString(value), sep),
                "text/plain" => Convert.ToString(value),
                _ => Plain(value)
            };
        }

        var parser = new DataWeaveSubset();
        parser.Lex(body);
        var expr = parser.Whole();
        var result = expr(scope);
        var apex = ApexValue(result);
        string text = output switch
        {
            "application/json" => ToJson(result, indent),
            "application/csv" => ToCsv(result),
            "application/xml" => ToXml(result),
            "application/dw" => result is string ? ToJson(result, false) : result is DwList or DwObj ? JSON.serialize(apex) : Text(result),
            _ => result is DwList or DwObj ? JSON.serialize(apex) : Text(result)
        };
        return new DataWeave.Result(output is "application/json" or "application/csv" or "application/xml" or "text/plain" ? text : apex, text);
    }

    private Func<Scope, object> Whole()
    {
        var expr = IsBareEntry() ? Entries(false) : Expr();
        if (pos < toks.Count) throw Error();
        return expr;
    }

    private bool IsBareEntry()
    {
        if (pos >= toks.Count) return false;
        if (toks[pos].Kind is "id" or "str") return Peek(1) is ":" or "@";
        if (Peek() != "(") return false;
        var depth = 0;
        for (var i = pos; i < toks.Count; i++)
        {
            if (toks[i].Kind != "op") continue;
            if (toks[i].Text == "(") depth++;
            else if (toks[i].Text == ")" && --depth == 0) return Peek(i + 1 - pos) == ":";
        }
        return false;
    }

    private void SkipType()
    {
        if (!Eat(":")) return;
        pos++;
        while (Eat("::")) pos++;
    }

    private void Define(Scope scope)
    {
        var name = toks[pos++].Text;
        var names = new global::System.Collections.Generic.List<string>();
        Need("(");
        while (!Eat(")")) { names.Add(toks[pos++].Text); SkipType(); Eat(","); }
        SkipType();
        Need("=");
        scope.Vars[name] = new Lambda { Params = names.ToArray(), Body = Whole(), Env = scope };
    }

    private void Lex(string s)
    {
        for (var i = 0; i < s.Length;)
        {
            if (s[i] == '/' && toks.Count > 0 && toks[^1] is ("id", "matches" or "match"))
            {
                var re = Regex.Match(s.Substring(i), @"^/((?:\\.|[^/\\\n])+)/");
                if (re.Success)
                {
                    toks.Add(("re", re.Groups[1].Value));
                    i += re.Length;
                    continue;
                }
            }

            var m = Lexer.Match(s, i);
            if (!m.Success) throw new DataWeaveScriptException("Unsupported DataWeave syntax near: " + s.Substring(i, Clr.Math.Min(20, s.Length - i)));
            i += m.Length;
            foreach (var k in new[] { "str", "num", "id", "op" })
                if (m.Groups[k].Success) toks.Add((k, m.Value));
        }
    }

    private string Peek(int o = 0) => pos + o < toks.Count && toks[pos + o].Kind is not ("str" or "re") ? toks[pos + o].Text : "";
    private bool Eat(string t) { if (Peek() != t) return false; pos++; return true; }
    private void Need(string t) { if (!Eat(t)) throw Error(); }
    private DataWeaveScriptException Error() => new("Unsupported or invalid DataWeave expression near: " + (pos < toks.Count ? toks[pos].Text : "end of script"));

    private static readonly string[][] Levels =
    {
        new[] { "default", "orElse" }, new[] { "map", "filter", "mapObject" }, new[] { "or" }, new[] { "and" }, new[] { "==", "!=", "<", ">", "<=", ">=", "matches" },
        new[] { "++" }, new[] { "+", "-" }, new[] { "*", "/" }, new[] { ">>" }
    };

    private Func<Scope, object> Expr()
    {
        if (Eat("if"))
        {
            var c = Expr(); var a = Expr(); Need("else"); var b = Expr();
            return s => c(s) is true ? a(s) : b(s);
        }

        if (Peek() == "(" && IsLambdaHead())
        {
            var fn = LambdaArg();
            return s => fn(s);
        }

        var e = Binary(0);
        while (Eat("as"))
        {
            var type = toks[pos++].Text;
            Func<Scope, object> cls = null, format = null;
            if (Eat("{"))
            {
                while (!Eat("}"))
                {
                    var key = toks[pos++].Text.Trim('"', '\'');
                    Need(":");
                    var v = Expr();
                    if (key == "class") cls = v; else if (key == "format") format = v;
                    Eat(",");
                }
            }

            var inner = e;
            e = s => Coerce(inner(s), type, cls == null ? null : Text(cls(s)), format == null ? null : Text(format(s)));
        }

        if (Eat("match"))
        {
            Need("{");
            var subject = e;
            var cases = new global::System.Collections.Generic.List<(Func<Scope, object> When, Func<Scope, object> Then, bool Pattern)>();
            Func<Scope, object> otherwise = null;
            while (!Eat("}"))
            {
                if (Eat("else")) { Need("->"); otherwise = Expr(); continue; }
                Need("case");
                var pattern = Eat("matches");
                var when = Binary(2);
                Need("->");
                cases.Add((when, Expr(), pattern));
            }
            e = s =>
            {
                var v = subject(s);
                foreach (var (when, then, pattern) in cases)
                {
                    var expected = when(s);
                    if (pattern)
                    {
                        var hit = FullMatch(v, expected);
                        if (hit != null) return then(Bind(s, hit.Groups.Cast<Group>().Select(g => (object)g.Value).ToList()));
                    }
                    else if (Equals(v, expected)) return then(s);
                }

                return otherwise != null ? otherwise(Bind(s, v)) : throw new DataWeaveScriptException("No match for: " + Text(v));
            };
        }

        return e;
    }

    private static Scope Bind(Scope outer, object value)
    {
        var scope = new Scope { Outer = outer };
        scope.Vars["$"] = value;
        return scope;
    }

    private static Match FullMatch(object value, object pattern)
    {
        if (value is not string text) return null;
        var hit = Regex.Match(text, "^(?:" + Text(pattern) + ")$");
        return hit.Success ? hit : null;
    }

    private Func<Scope, object> Binary(int level)
    {
        if (level == Levels.Length) return Postfix();
        var left = Binary(level + 1);
        while (Array.IndexOf(Levels[level], Peek()) >= 0)
        {
            var op = toks[pos++].Text;
            var l = left;
            if (op == "mapObject")
            {
                var fn = LambdaArg();
                left = s =>
                {
                    if (l(s) is not DwObj obj) return null;
                    var f = fn(s);
                    var res = new DwObj();
                    for (var i = 0; i < obj.Count; i++)
                        if (f.Call(obj.Entries[i].Value, obj.Entries[i].Key, (decimal)i) is DwObj part) res.Entries.AddRange(part.Entries);
                    return res;
                };
                continue;
            }

            if (op is "map" or "filter")
            {
                var fn = LambdaArg();
                left = s =>
                {
                    var items = l(s) as DwList;
                    if (items == null) return null;
                    var f = fn(s);
                    var res = new DwList();
                    for (var i = 0; i < items.Count; i++)
                    {
                        var r = f.Call(items[i], (decimal)i);
                        if (op == "map") res.Add(r); else if (r is true) res.Add(items[i]);
                    }
                    return res;
                };
                continue;
            }

            var right = Binary(level + 1);
            left = s => Apply(op, l(s), right, s);
        }

        return left;
    }

    private bool IsLambdaHead()
    {
        var i = 1;
        while (pos + i < toks.Count && (toks[pos + i].Kind == "id" || Peek(i) == ",")) i++;
        return Peek(i) == ")" && Peek(i + 1) == "->";
    }

    private Func<Scope, Lambda> LambdaArg()
    {
        var start = pos;
        var names = new global::System.Collections.Generic.List<string>();
        var wrapped = false;
        if (Peek() == "(" && Peek(1) == "(") { pos++; wrapped = true; if (!IsLambdaHead()) pos--; }
        if (Eat("("))
        {
            while (pos < toks.Count && toks[pos].Kind == "id") { names.Add(toks[pos++].Text); if (!Eat(",")) break; }
            if (Eat(")") && Eat("->"))
            {
                var body = IsBareEntry() ? Entries(false) : Expr();
                if (wrapped) Need(")");
                var ps = names.ToArray();
                return s => new Lambda { Params = ps, Body = body, Env = s };
            }
        }

        pos = start;
        var implicitBody = Binary(2);
        return s => new Lambda { Params = Array.Empty<string>(), Body = implicitBody, Env = s };
    }

    private Func<Scope, object> Postfix()
    {
        var e = Primary();
        while (true)
        {
            var inner = e;
            if (Eat("."))
            {
                var key = toks[pos++].Text.Trim('"', '\'');
                e = s => Select(inner(s), key);
            }
            else if (Peek() == "[" )
            {
                pos++;
                var idx = Expr();
                Need("]");
                e = s =>
                {
                    var v = inner(s); var i = idx(s);
                    if (v is DwList l) { var n = (int)Num(i); if (n < 0) n += l.Count; return n >= 0 && n < l.Count ? l[n] : null; }
                    return Select(v, Text(i));
                };
            }
            else return e;
        }
    }

    private static object Select(object v, string key) => v switch
    {
        DwObj o => o.TryGetValue(key, out var r) ? r : null,
        DwList l => l.Select(x => Select(x, key)).ToList(),
        _ => null
    };

    private Func<Scope, object> Primary()
    {
        if (pos >= toks.Count) throw Error();
        var (kind, text) = toks[pos++];
        if (kind == "str") { var lit = Regex.Unescape(text.Substring(1, text.Length - 2)); return _ => lit; }
        if (kind == "re") return _ => text;
        if (kind == "num") { var n = decimal.Parse(text, CultureInfo.InvariantCulture); return _ => n; }
        if (kind == "id")
        {
            switch (text)
            {
                case "true": return _ => true;
                case "false": return _ => false;
                case "null": return _ => null;
                case "not": { var x = Postfix(); return s => x(s) is not true; }
            }

            while (Eat("::")) text = toks[pos++].Text;
            var fnName = text;
            if (Eat("("))
            {
                var args = new global::System.Collections.Generic.List<Func<Scope, object>>();
                while (!Eat(")")) { args.Add(Expr()); Eat(","); }
                return s =>
                {
                    var values = args.Select(a => a(s)).ToArray();
                    return s.TryGet(fnName, out var user) && user is Lambda fn ? fn.Call(values) : Function(fnName, values);
                };
            }

            return s => s.TryGet(text, out var v) ? v : throw new DataWeaveScriptException("Unable to resolve reference of: " + text);
        }

        switch (text)
        {
            case "-": { var x = Postfix(); return s => -Num(x(s)); }
            case "(":
                if (IsBareEntry()) { var inner = Entries(false); Need(")"); return inner; }
                { var x = Expr(); Need(")"); return x; }
            case "[":
            {
                var items = new global::System.Collections.Generic.List<Func<Scope, object>>();
                while (!Eat("]")) { items.Add(Expr()); Eat(","); }
                return s => items.Select(i => i(s)).ToList();
            }
            case "{":
                return Entries(true);
        }

        pos--;
        throw Error();
    }

    private Func<Scope, object> Entries(bool braced, string close = "}")
    {
        var entries = new global::System.Collections.Generic.List<(Func<Scope, object> K, Func<Scope, object> A, Func<Scope, object> V)>();
        while (braced ? !Eat(close) : pos < toks.Count && Peek() != ")")
        {
            Func<Scope, object> k, attrs = null;
            var spread = Peek() == "(";
            if (spread) k = Primary();
            else { var key = toks[pos++].Text.Trim('"', '\''); k = _ => key; }
            if (Eat("@")) { Need("("); attrs = Entries(true, ")"); }
            if (spread && Peek() != ":") entries.Add((k, null, null));
            else
            {
                Need(":");
                entries.Add((k, attrs, IsBareEntry() ? Entries(false) : Expr()));
            }
            Eat(",");
        }

        return s =>
        {
            var o = new DwObj();
            foreach (var (k, a, v) in entries)
            {
                if (v != null) { o.Entries.Add((Text(k(s)), v(s), a?.Invoke(s) as DwObj)); continue; }
                switch (k(s))
                {
                    case DwObj one: o.Entries.AddRange(one.Entries); break;
                    case DwList many: foreach (var part in many.OfType<DwObj>()) o.Entries.AddRange(part.Entries); break;
                }
            }
            return o;
        };
    }

    private static object Function(string name, object[] a) => name switch
    {
        "log" => a[^1],
        "appendIfMissing" => a[0] == null ? null : Text(a[0]).EndsWith(Text(a[1]), StringComparison.Ordinal) ? Text(a[0]) : Text(a[0]) + Text(a[1]),
        "try" => Try((Lambda)a[0]),
        "pluralize" => Pluralize(Text(a[0])),
        "upper" => Text(a[0]).ToUpperInvariant(),
        "lower" => Text(a[0]).ToLowerInvariant(),
        "trim" => Text(a[0]).Trim(),
        "sizeOf" => (decimal)(a[0] is DwList l ? l.Count : a[0] is DwObj o ? o.Count : Text(a[0]).Length),
        "isEmpty" => a[0] == null || a[0] is DwList { Count: 0 } || a[0] is DwObj { Count: 0 } || a[0] is "",
        "sum" => ((DwList)a[0]).Sum(Num),
        "joinBy" => string.Join(Text(a[1]), ((DwList)a[0]).Select(Text)),
        "splitBy" => Text(a[0]).Split(Text(a[1])).Cast<object>().ToList(),
        _ => throw new DataWeaveScriptException("Unsupported DataWeave function: " + name)
    };

    private static object Try(Lambda fn)
    {
        var result = new DwObj();
        try
        {
            var value = fn.Call();
            result["success"] = true;
            result["result"] = value;
        }
        catch (Clr.Exception e)
        {
            result["success"] = false;
            result["error"] = new DwObj { ["message"] = e.Message };
        }

        return result;
    }

    private static object Apply(string op, object l, Func<Scope, object> rhs, Scope s)
    {
        switch (op)
        {
            case "or": return l is true || rhs(s) is true;
            case "and": return l is true && rhs(s) is true;
            case "default": return l ?? rhs(s);
            case "orElse": return Select(l, "success") is true ? Select(l, "result") : rhs(s);
        }

        var r = rhs(s);
        switch (op)
        {
            case ">>": return l;
            case "matches": return FullMatch(l, r) != null;
            case "==": return Equals(l, r);
            case "!=": return !Equals(l, r);
            case "<": return Cmp(l, r) < 0;
            case ">": return Cmp(l, r) > 0;
            case "<=": return Cmp(l, r) <= 0;
            case ">=": return Cmp(l, r) >= 0;
            case "++": return l is DwList a && r is DwList b ? a.Concat(b).ToList() : Text(l) + Text(r);
            case "+": return Num(l) + Num(r);
            case "-": return Num(l) - Num(r);
            case "*": return Num(l) * Num(r);
            default:
                var d = Num(r);
                if (d == 0) throw new DataWeaveScriptException("Division by zero.");
                return Num(l) / d;
        }
    }

    private static int Cmp(object l, object r) => l is decimal || r is decimal ? Num(l).CompareTo(Num(r)) : string.CompareOrdinal(Text(l), Text(r));
    private static decimal Num(object v) => v is decimal d ? d : decimal.Parse(Text(v), CultureInfo.InvariantCulture);

    private static string Text(object v) => v switch
    {
        null => "",
        bool b => b ? "true" : "false",
        decimal d => d.ToString("0.############################", CultureInfo.InvariantCulture),
        _ => Convert.ToString(v, CultureInfo.InvariantCulture)
    };

    private static object Coerce(object v, string type, string cls, string format)
    {
        if (v == null) return null;
        switch (type)
        {
            case "String":
                return format != null && DateTime.TryParse(Text(v), CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal, out var dt)
                    ? new Datetime(global::System.DateTime.SpecifyKind(dt, DateTimeKind.Utc)).format(format.Replace("uuuu", "yyyy"), "GMT") : Text(v);
            case "Number": return Num(v);
            case "Boolean": return v is bool ? v : bool.Parse(Text(v));
            case "Date":
                if (v is string day && !DateTime.TryParseExact(day, format ?? "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
                    throw new DataWeaveScriptException("Cannot coerce String (" + day + ") to Date");
                return Date.valueOf(Text(v));
            case "DateTime":
                if (v is string stamp && Regex.IsMatch(stamp, @"^\d{4}-\d{2}-\d{2}T") && DateTime.TryParse(stamp, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var utc))
                    return new Datetime(DateTime.SpecifyKind(utc, DateTimeKind.Utc));
                return Datetime.valueOf(Text(v));
            case "Time":
            case "LocalTime":
                var time = TimeSpan.Parse(Text(v).TrimEnd('Z'), CultureInfo.InvariantCulture);
                return new Time(time.Hours, time.Minutes, time.Seconds, time.Milliseconds);
            case "Array": return v;
            case "Object":
                if (cls == null) return v;
                return JSON.deserialize(JSON.serialize(ApexValue(v)), Type.forName(cls));
        }

        throw new DataWeaveScriptException("Unsupported DataWeave coercion: " + type);
    }

    private static object Plain(object v)
    {
        v = ApexBoxing.Unbox(v);
        switch (v)
        {
            case null or string or bool or decimal: return v;
            case int or long or double or float: return Convert.ToDecimal(v, CultureInfo.InvariantCulture);
            case ID id: return id.ToString();
            case SObject rec:
                var fields = new DwObj { IgnoreCase = true };
                foreach (var p in rec.getPopulatedFieldsAsMap()) fields[p.Key] = p.Value is Datetime t ? t.toDateTime().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture) : Plain(p.Value);
                return fields;
            case IDictionary d:
                var o = new DwObj();
                foreach (DictionaryEntry e in d) o[Convert.ToString(e.Key)] = Plain(e.Value);
                return o;
            case IEnumerable list: return list.Cast<object>().Select(Plain).ToList();
            default: return Plain(JSON.deserializeUntyped(JSON.serialize(v)));
        }
    }

    private static object ApexValue(object v)
    {
        if (v is DwList l) return new List<object>(l.Select(ApexValue));
        if (v is DwObj o)
        {
            var m = new Map<string, object>();
            foreach (var p in o) m.put(p.Key, ApexValue(p.Value));
            return m;
        }

        return v;
    }

    private static DwList Csv(string text, char sep)
    {
        var rows = new global::System.Collections.Generic.List<global::System.Collections.Generic.List<string>>();
        var row = new global::System.Collections.Generic.List<string>();
        var cell = new StringBuilder();
        var quoted = false;
        text = (text ?? "").Replace("\r\n", "\n");
        for (var i = 0; i <= text.Length; i++)
        {
            var c = i < text.Length ? text[i] : '\n';
            if (quoted)
            {
                if (c == '"' && i + 1 < text.Length && text[i + 1] == '"') { cell.Append('"'); i++; }
                else if (c == '"') quoted = false;
                else cell.Append(c);
            }
            else if (c == '"') quoted = true;
            else if (c == sep) { row.Add(cell.ToString()); cell.Clear(); }
            else if (c == '\n')
            {
                row.Add(cell.ToString()); cell.Clear();
                if (row.Count > 1 || row[0].Length > 0) rows.Add(row);
                row = new();
            }
            else cell.Append(c);
        }

        var result = new DwList();
        for (var r = 1; r < rows.Count; r++)
        {
            var o = new DwObj();
            for (var c = 0; c < rows[0].Count; c++) o[rows[0][c]] = c < rows[r].Count ? rows[r][c] : "";
            result.Add(o);
        }

        return result;
    }

    private static readonly Dictionary<string, string> Irregular = new(StringComparer.OrdinalIgnoreCase)
    {
        ["person"] = "people", ["man"] = "men", ["woman"] = "women", ["child"] = "children", ["tooth"] = "teeth", ["foot"] = "feet",
        ["mouse"] = "mice", ["goose"] = "geese", ["ox"] = "oxen", ["die"] = "dice", ["datum"] = "data", ["medium"] = "media",
        ["cactus"] = "cacti", ["criterion"] = "criteria", ["analysis"] = "analyses", ["index"] = "indices", ["leaf"] = "leaves",
        ["life"] = "lives", ["knife"] = "knives", ["wife"] = "wives", ["wolf"] = "wolves", ["half"] = "halves", ["potato"] = "potatoes",
        ["tomato"] = "tomatoes", ["hero"] = "heroes", ["quiz"] = "quizzes", ["deer"] = "deer", ["sheep"] = "sheep", ["fish"] = "fish",
        ["series"] = "series", ["species"] = "species", ["moose"] = "moose", ["information"] = "information", ["equipment"] = "equipment"
    };

    private static string Pluralize(string w)
    {
        if (w.Length == 0) return w;
        if (Irregular.TryGetValue(w, out var p)) return char.IsUpper(w[0]) ? char.ToUpperInvariant(p[0]) + p.Substring(1) : p;
        if (Regex.IsMatch(w, "(s|x|z|ch|sh)$", RegexOptions.IgnoreCase)) return w + "es";
        if (Regex.IsMatch(w, "[^aeiou]y$", RegexOptions.IgnoreCase)) return w.Substring(0, w.Length - 1) + "ies";
        return w + "s";
    }

    private static string ToJson(object v, bool indent)
    {
        var sb = new StringBuilder();
        WriteJson(sb, v, indent ? 0 : -1);
        return sb.ToString();
    }

    private static void WriteJson(StringBuilder sb, object v, int depth)
    {
        void Break(int d) { if (d >= 0) sb.Append('\n').Append(' ', d * 2); }
        var next = depth < 0 ? -1 : depth + 1;
        switch (v)
        {
            case null: sb.Append("null"); break;
            case string s:
                sb.Append('"');
                foreach (var c in s)
                {
                    switch (c)
                    {
                        case '"': sb.Append("\\\""); break;
                        case '\\': sb.Append("\\\\"); break;
                        case '\n': sb.Append("\\n"); break;
                        case '\r': sb.Append("\\r"); break;
                        case '\t': sb.Append("\\t"); break;
                        default: if (c < ' ') sb.Append("\\u").Append(((int)c).ToString("x4")); else sb.Append(c); break;
                    }
                }
                sb.Append('"');
                break;
            case DwList l:
                if (l.Count == 0) { sb.Append("[]"); break; }
                sb.Append('[');
                for (var i = 0; i < l.Count; i++) { if (i > 0) sb.Append(','); Break(next); WriteJson(sb, l[i], next); }
                Break(depth);
                sb.Append(']');
                break;
            case DwObj o:
                if (o.Count == 0) { sb.Append("{}"); break; }
                sb.Append('{');
                for (var i = 0; i < o.Count; i++)
                {
                    if (i > 0) sb.Append(',');
                    Break(next);
                    WriteJson(sb, o.Entries[i].Key, next);
                    sb.Append(depth < 0 ? ":" : ": ");
                    WriteJson(sb, o.Entries[i].Value, next);
                }
                Break(depth);
                sb.Append('}');
                break;
            case bool or decimal: sb.Append(Text(v)); break;
            default: sb.Append(JSON.serialize(v)); break;
        }
    }

    private static string ToXml(object v)
    {
        if (v is not DwObj root || root.Count != 1) throw new DataWeaveScriptException("Trying to output non-whitespace characters outside main element tree");
        var sb = new StringBuilder("<?xml version='1.0' encoding='UTF-8'?>");
        WriteXml(sb, root, 0);
        return sb.ToString();
    }

    private static void WriteXml(StringBuilder sb, DwObj o, int depth)
    {
        static string Esc(object x) => global::System.Security.SecurityElement.Escape(Text(x));
        foreach (var (key, value, attrs) in o.Entries)
        {
            foreach (var item in value as DwList ?? new DwList { value })
            {
                sb.Append('\n').Append(' ', depth * 2).Append('<').Append(key);
                if (attrs != null) foreach (var a in attrs) sb.Append(' ').Append(a.Key).Append("=\"").Append(Esc(a.Value)).Append('"');
                if (item == null) { sb.Append("/>"); continue; }
                sb.Append('>');
                if (item is DwObj child) { WriteXml(sb, child, depth + 1); sb.Append('\n').Append(' ', depth * 2); }
                else sb.Append(Esc(item));
                sb.Append("</").Append(key).Append('>');
            }
        }
    }

    private static string ToCsv(object v)
    {
        var rows = (v as DwList ?? new DwList()).OfType<DwObj>().ToList();
        if (rows.Count == 0) return "";
        var keys = rows[0].Keys.ToList();
        static string Q(string s) => s.IndexOfAny(new[] { ',', '"', '\n' }) >= 0 ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;
        return string.Join(",", keys.Select(Q)) + "\n" + string.Concat(rows.Select(r => string.Join(",", keys.Select(k => Q(Text(Select(r, k))))) + "\n"));
    }
}
