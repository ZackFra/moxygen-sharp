using System.Collections.Concurrent;
using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.RegularExpressions;
using Sys = global::System;

namespace Apex.System
{
    internal static class Wide8CCompat
    {
        // ---------- Math ----------

        // Java's cbrt returns the correctly rounded root, so perfect cubes come back exact.
        internal static double Cbrt(double x)
        {
            var r = Sys.Math.Cbrt(x);
            if (double.IsNaN(x) || double.IsInfinity(x) || x == 0) return r;
            var a = Sys.Math.Abs(x);
            var best = Sys.Math.Abs(r);
            var whole = Sys.Math.Round(best);
            if (whole > 0 && whole < 1e6 && whole * whole * whole == a) return Sys.Math.CopySign(whole, x);
            if (a is < 1e-90 or > 1e90) return r;
            // Pick the neighbour whose exact cube lies closest.
            var target = Scaled(a, 1);
            var error = BigInteger.Abs(Scaled(best, 3) - target);
            var origin = best;
            foreach (var next in new[] { Sys.Math.BitIncrement(origin), Sys.Math.BitDecrement(origin), Sys.Math.BitIncrement(Sys.Math.BitIncrement(origin)), Sys.Math.BitDecrement(Sys.Math.BitDecrement(origin)) })
            {
                var e = BigInteger.Abs(Scaled(next, 3) - target);
                if (e < error) (best, error) = (next, e);
            }
            return Sys.Math.CopySign(best, x);
        }

        private static BigInteger Scaled(double d, int power)
        {
            var bits = BitConverter.DoubleToInt64Bits(d);
            var exp = (int)((bits >> 52) & 0x7FF) - 1075;
            BigInteger m = (bits & 0xFFFFFFFFFFFFFL) | (1L << 52);
            return BigInteger.Pow(m, power) << (exp * power + 1500);
        }

        // ---------- Double.valueOf ----------

        private static readonly Regex JavaDouble = new(@"^[+-]?(?:(?:[0-9]+\.?[0-9]*|\.[0-9]+)(?:[eE][+-]?[0-9]+)?[dDfF]?|Infinity|NaN|0[xX][0-9a-fA-F.]+[pP][+-]?[0-9]+[dDfF]?)$", RegexOptions.Compiled);

        internal static double ParseDouble(object value)
        {
            if (ApexBoxing.Unbox(value) is not string text) return Double.valueOf(value);
            var t = text.Trim();
            if (!JavaDouble.IsMatch(t)) throw new TypeException("Invalid double: " + text);
            switch (t.TrimStart('+', '-'))
            {
                case "NaN": return double.NaN;
                case "Infinity": return t[0] == '-' ? double.NegativeInfinity : double.PositiveInfinity;
            }
            if ("dDfF".Contains(t[^1])) t = t[..^1];
            if (t.Contains("0x", StringComparison.OrdinalIgnoreCase))
            {
                var parts = t.TrimStart('+', '-').Substring(2).ToLowerInvariant().Split('p');
                var mant = parts[0].Split('.');
                double v = 0;
                foreach (var c in mant[0]) v = v * 16 + Convert.ToInt32(c.ToString(), 16);
                if (mant.Length > 1) { var s = 1 / 16.0; foreach (var c in mant[1]) { v += s * Convert.ToInt32(c.ToString(), 16); s /= 16; } }
                v = Sys.Math.ScaleB(v, int.Parse(parts[1], CultureInfo.InvariantCulture));
                return t[0] == '-' ? -v : v;
            }
            return double.Parse(t, NumberStyles.Float, CultureInfo.InvariantCulture);
        }

        // ---------- Unicode case folding ----------

        // Characters that Java folds together under (?iu) beyond a simple upper/lower pair.
        private static readonly string[] FoldGroups =
        {
            "\u03A3\u03C3\u03C2", "\u0392\u03B2\u03D0", "\u0395\u03B5\u03F5", "\u0398\u03B8\u03D1\u03F4", "\u039A\u03BA\u03F0",
            "\u039C\u03BC\u00B5", "\u03A0\u03C0\u03D6", "\u03A1\u03C1\u03F1", "\u03A6\u03C6\u03D5", "\u0399\u03B9\u0345\u1FBE",
            "\u03A9\u03C9\u2126", "kK\u212A", "\u00C5\u00E5\u212B", "\u0412\u0432\u1C80", "\u0414\u0434\u1C81", "\u041E\u043E\u1C82",
            "\u0421\u0441\u1C83", "\u0422\u0442\u1C84\u1C85", "\u042A\u044A\u1C86", "\u0462\u0463\u1C87", "\u1E60\u1E61\u1E9B",
        };

        private static readonly Regex Flags = new(@"\G\(\?([a-zA-Z]*)(?:-([a-zA-Z]*))?([):])", RegexOptions.Compiled);

        private static string Esc(char c) => @"\u" + ((int)c).ToString("X4");

        private static int Unit(string p, int i, out int len)
        {
            len = 1;
            if (i >= p.Length) return -1;
            var c = p[i];
            if (c != '\\') return c;
            if (i + 1 >= p.Length) { return -1; }
            var n = p[i + 1];
            len = 2;
            if (n == 'u' && i + 6 <= p.Length && int.TryParse(p.AsSpan(i + 2, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var u)) { len = 6; return u; }
            if (n == 'x' && i + 4 <= p.Length && int.TryParse(p.AsSpan(i + 2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var h)) { len = 4; return h; }
            if (n is 'p' or 'P' or 'k' && i + 2 < p.Length && p[i + 2] is '{' or '<')
            {
                var e = p.IndexOf(p[i + 2] == '{' ? '}' : '>', i + 3);
                if (e > 0) len = e - i + 1;
            }
            else if (n == 'c') len = Sys.Math.Min(3, p.Length - i);
            else if (n == 'Q')
            {
                var e = p.IndexOf(@"\E", i + 2, StringComparison.Ordinal);
                len = (e < 0 ? p.Length : e + 2) - i;
            }
            return -1;
        }

        internal static string Fold(string p)
        {
            if (p == null || !p.Contains("(?") || p.IndexOfAny(new[] { 'u', 'U' }) < 0) return p;
            var sb = new StringBuilder(p.Length + 32);
            var stack = new Stack<(bool I, bool U)>();
            (bool I, bool U) f = (false, false);
            for (var i = 0; i < p.Length;)
            {
                var c = p[i];
                var on = f.I && f.U;
                if (c == '(')
                {
                    var m = Flags.Match(p, i);
                    if (m.Success && m.Groups[1].Length + m.Groups[2].Length > 0)
                    {
                        if (m.Groups[3].Value == ":") stack.Push(f);
                        string yes = m.Groups[1].Value, no = m.Groups[2].Value;
                        if (yes.Contains('i')) f.I = true;
                        if (yes.Contains('u')) f.U = true;
                        if (yes.Contains('U')) f = (f.I, true);
                        if (no.Contains('i')) f.I = false;
                        if (no.Contains('u')) f.U = false;
                        sb.Append(m.Value);
                        i += m.Length;
                        continue;
                    }
                    stack.Push(f);
                    var len = 1;
                    if (i + 2 < p.Length && p[i + 1] == '?' && p[i + 2] == '<' && i + 3 < p.Length && p[i + 3] is not ('=' or '!') && p.IndexOf('>', i) is > 0 and var end) len = end - i + 1;
                    sb.Append(p, i, len);
                    i += len;
                    continue;
                }
                if (c == ')')
                {
                    if (stack.Count > 0) f = stack.Pop();
                    sb.Append(c);
                    i++;
                    continue;
                }
                if (c == '[')
                {
                    var j = i + 1;
                    if (j < p.Length && p[j] == '^') j++;
                    var extra = new StringBuilder();
                    var first = true;
                    while (j < p.Length && (p[j] != ']' || first))
                    {
                        first = false;
                        var lo = Unit(p, j, out var len);
                        j += len;
                        var hi = lo;
                        if (j + 1 < p.Length && p[j] == '-' && p[j + 1] != ']')
                        {
                            hi = Unit(p, j + 1, out len);
                            j += 1 + len;
                        }
                        if (!on || lo < 0 || hi < lo) continue;
                        foreach (var g in FoldGroups)
                            if (g.Any(ch => ch >= lo && ch <= hi))
                                foreach (var ch in g) if (ch < lo || ch > hi) extra.Append(Esc(ch));
                    }
                    if (j >= p.Length) { sb.Append(p, i, p.Length - i); break; }
                    sb.Append(p, i, j - i).Append(extra).Append(']');
                    i = j + 1;
                    continue;
                }
                var u = Unit(p, i, out var size);
                var group = on && u >= 0 ? FoldGroups.FirstOrDefault(g => g.Contains((char)u)) : null;
                if (group != null) sb.Append('[').Append(string.Concat(group.Select(Esc))).Append(']');
                else sb.Append(p, i, size);
                i += size;
            }
            return sb.ToString();
        }

        // ---------- Describe ----------

        private static readonly HashSet<string> ReadOnlyObjects = new(StringComparer.OrdinalIgnoreCase)
        {
            "AsyncApexJob", "CronTrigger", "CronJobDetail", "ApexClass", "ApexTrigger", "ApexPage", "ApexComponent", "ApexLog",
            "ApexTestResult", "ApexTestRunResult", "LoginHistory", "Organization", "StaticResource", "SetupAuditTrail", "UserLicense",
        };

        internal static bool ReadOnlyObject(string o, OrgACompat.O flag) =>
            o != null && flag is OrgACompat.O.Createable or OrgACompat.O.Updateable or OrgACompat.O.Deletable && ReadOnlyObjects.Contains(o);

        // ---------- Dynamic SOQL ----------

        private const string Lit = @"'(?:\\.|[^'\\])*'";
        private static readonly Regex IdFilter = new(@"(?<![\w.:$])(?<f>[A-Za-z]\w*(?:\.[A-Za-z]\w*)*)\s*(?:(?:=|!=|<>)\s*(?<v>" + Lit + @")|\s(?:NOT\s+)?IN\s*\(\s*(?<v>" + Lit + @")(?:\s*,\s*(?<v>" + Lit + @"))*\s*\))", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex Inner = new(@"\(\s*SELECT\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        internal static void CheckIdLiterals(string target, string where)
        {
            if (where.IndexOf('\'') < 0) return;
            var masked = DataCompatRuntime.Mask(where);
            for (var m = Inner.Match(masked); m.Success; m = Inner.Match(masked))
            {
                var end = SoqlCompat.Close(masked, m.Index);
                if (end < 0) return;
                var blank = new string(' ', end - m.Index + 1);
                masked = masked[..m.Index] + blank + masked[(end + 1)..];
                where = where[..m.Index] + blank + where[(end + 1)..];
            }
            foreach (Match m in IdFilter.Matches(where))
            {
                if (masked[m.Index] != where[m.Index]) continue;
                foreach (Capture v in m.Groups["v"].Captures)
                {
                    var text = v.Value[1..^1];
                    if (text.Length is 0 or 15 or 18) continue;
                    if (!IsIdPath(target, m.Groups["f"].Value)) break;
                    throw new QueryException("invalid ID field: " + text);
                }
            }
        }

        private static bool IsIdPath(string target, string path)
        {
            var parts = path.Split('.');
            for (var i = 0; i < parts.Length - 1; i++)
            {
                var to = SoqlCompat.Relationship(target, parts[i])?.getReferenceTo();
                if (to == null || to.Count != 1) return false;
                target = to[0].ToString();
                if (!target.EndsWith("__c", StringComparison.OrdinalIgnoreCase) && OrgACompat.Object(target) == null) return false;
            }
            var name = parts[^1];
            if (name.Equals("Id", StringComparison.OrdinalIgnoreCase)) return true;
            var field = SoqlCompat.Field(target, name);
            if (field == null || field.getType() != DisplayType.REFERENCE) return false;
            return name.EndsWith("__c", StringComparison.OrdinalIgnoreCase)
                ? field.HasDeclaredType
                : OrgACompat.Find(target, name)?.Type == "reference";
        }
    }

    public partial class SObject
    {
        private static readonly HashSet<string> DerivedFields = new(StringComparer.OrdinalIgnoreCase)
        {
            "IsDeleted", "MasterRecordId", "LastActivityDate", "LastViewedDate", "LastReferencedDate", "PhotoUrl",
            "Opportunity.ExpectedRevenue", "Opportunity.IsClosed", "Opportunity.IsWon", "Opportunity.ForecastCategory",
            "Opportunity.HasOpportunityLineItem", "Opportunity.PushCount", "Opportunity.LastStageChangeDate", "Opportunity.FiscalQuarter",
            "Opportunity.FiscalYear", "Opportunity.Fiscal", "Opportunity.HasOpenActivity", "Opportunity.HasOverdueTask",
            "Case.CaseNumber", "Case.IsClosed", "Case.ClosedDate", "Case.ContactPhone", "Case.ContactMobile", "Case.ContactEmail", "Case.ContactFax",
            "Contact.IsEmailBounced", "Lead.ConvertedDate", "Lead.ConvertedAccountId", "Lead.ConvertedContactId", "Lead.ConvertedOpportunityId",
        };

        public object UserPut(string name, object value) { value = W24BPut(name, value); name = W24BCanonical(name); CheckEditable(name); CheckMutingPut(name); return put(name, value is Date ? Wide23CCompat.Put(ApiName, name, value) : value); }
        public object UserPut(SObjectField field, object value) { CheckTokenOwner(field); return UserPut(field.getDescribe().getName(), value); }

        // Fields the platform derives cannot be assigned through put.
        private void CheckEditable(string name)
        {
            if (EventBusRuntime.IsEvent(ApiName) && string.Equals(name, "EventUuid", StringComparison.OrdinalIgnoreCase)) throw new SObjectException("Field EventUuid is not editable");
            if (name == null || !StrictObject(ApiName)) return;
            if (!DerivedFields.Contains(name) && !DerivedFields.Contains(ApiName + "." + name)) return;
            if (OrgACompat.Find(ApiName, name) is { } f && !f.Has(OrgACompat.F.Createable) && !f.Has(OrgACompat.F.Updateable))
                throw new SObjectException("Field " + (SoqlCompat.Field(ApiName, name)?.getName() ?? name) + " is not editable");
        }
    }

    public static partial class JSON
    {
        [ThreadStatic] private static bool userRead;

        public static object UserDeserialize(string json, Type apexType) => UserRead(json, apexType, false);
        public static object UserDeserializeStrict(string json, Type apexType) => UserRead(json, apexType, true);

        private static object UserRead(string json, Type apexType, bool strict)
        {
            var outer = userRead;
            userRead = true;
            try { return Wide10ACompat.Mark(ReadUser(json, apexType, strict)); }
            finally { userRead = outer; }
        }

        private static readonly Regex WholeText = new(@"^[+-]?[0-9]+$", RegexOptions.Compiled);
        private static readonly Regex RealText = new(@"^[+-]?(?:[0-9]+\.?[0-9]*|\.[0-9]+)(?:[eE][+-]?[0-9]+)?[dDfF]?$", RegexOptions.Compiled);

        private static object UserField(SObject sobj, string key, object value)
        {
            if (!userRead || value is not (string or bool) || sobj.ApiName == null) return value is string q ? QuotedNumber(sobj, key, q) : value;
            var field = SoqlCompat.Field(sobj.ApiName, key);
            var type = field?.getType();
            var kind = type switch
            {
                DisplayType.INTEGER => "int", DisplayType.LONG => "long", DisplayType.DOUBLE => "double",
                DisplayType.CURRENCY => "currency", DisplayType.PERCENT => "percent", _ => null
            };
            if (kind == null || !(field.HasDeclaredType || OrgACompat.Find(sobj.ApiName, key) != null)) return value is string s0 ? QuotedNumber(sobj, key, s0) : value;
            JSONException Bad(string token, string shown) => new($"Cannot deserialize instance of {kind} from {token} value {shown} or request may be missing a required field at [line:1, column:2]");
            if (value is bool b) throw Bad(b ? "VALUE_TRUE" : "VALUE_FALSE", b ? "true" : "false");
            var text = (string)value;
            var t = text.Trim();
            var whole = type is DisplayType.INTEGER or DisplayType.LONG;
            if (t.Length == 0) return type == DisplayType.INTEGER ? 0 : type == DisplayType.LONG ? 0L : (object)0m;
            var inv = CultureInfo.InvariantCulture;
            if (whole)
            {
                if (WholeText.IsMatch(t))
                {
                    if (type == DisplayType.INTEGER && int.TryParse(t, NumberStyles.AllowLeadingSign, inv, out var i)) return i;
                    if (type == DisplayType.LONG && long.TryParse(t, NumberStyles.AllowLeadingSign, inv, out var l)) return l;
                    return QuotedNumber(sobj, key, text);
                }
            }
            else
            {
                if (t is "NaN" or "Infinity" or "-Infinity") throw new MathException($"Cannot represent Double '{t}' as a Decimal");
                if (RealText.IsMatch(t))
                {
                    if ("dDfF".Contains(t[^1])) t = t[..^1];
                    return decimal.TryParse(t, NumberStyles.Float, inv, out var d) ? d : QuotedNumber(sobj, key, text);
                }
            }
            throw Bad("VALUE_STRING", text);
        }
    }

    public partial class JSONParser
    {
        private bool tooDeep;

        // The parser reads lazily, so nesting past the limit fails only when it is reached.
        private bool PastLimit(ref global::System.Text.Json.Utf8JsonReader reader)
        {
            if (reader.CurrentDepth < Wide6ECompat.JsonDepth || reader.TokenType is not (global::System.Text.Json.JsonTokenType.StartArray or global::System.Text.Json.JsonTokenType.StartObject)) return false;
            tooDeep = true;
            return true;
        }

        private void CheckDepth()
        {
            if (tooDeep) throw new JSONException($"Depth ({Wide6ECompat.JsonDepth + 1}) exceeds the maximum allowed nesting depth ({Wide6ECompat.JsonDepth})");
        }
    }

    public static partial class AsyncRuntime
    {
        // Jobs queued by @TestSetup finish with that transaction.
        internal static void EndSetup()
        {
            if (Jobs.Count > 0) Drain();
        }
    }

    public static partial class FormulaRuntime
    {
        internal static FormulaEvaluation EvaluateStrict(SObject record, FormulaDefinition definition)
        {
            SformulaHost.Strict = definition.Formula != null && (definition.Formula.Contains('/') || definition.Formula.Contains("MOD", StringComparison.OrdinalIgnoreCase));
            SformulaHost.DividedByZero = false;
            try
            {
                var result = Evaluate(record, definition);
                SformulaHost.CheckDivision();
                return result;
            }
            finally { SformulaHost.Strict = false; }
        }
    }

    internal static partial class SformulaHost
    {
        [ThreadStatic] internal static bool Strict;
        [ThreadStatic] internal static bool DividedByZero;

        internal static void CheckDivision()
        {
            if (DividedByZero) throw new FormulaEvaluationException("Division by zero");
        }

        internal static string PatchLazyCalls(string bundle) => bundle.Replace("    assertSupportedExpression(callee);\n",
            "    assertSupportedExpression(callee);\n    if (moxygenStrict && callee.type === 'Identifier' && moxygenLazy[callee.name]) { return moxygenLazy[callee.name](function (i) { return callback(expression.arguments[i], context); }, expression.arguments.length, context.context[callee.name]); }\n");

        private const string Wide8CAdapter = @"
var moxygenStrict = false;
var moxygenLazy = {
  IF: function (arg) { return arg(0) ? arg(1) : arg(2); },
  AND: function (arg, n) {
    var ret = true;
    for (var i = 0; i < n; i++) { var c = arg(i); if (c === false) { return false; } if (c == null) { ret = null; } }
    return ret;
  },
  OR: function (arg, n) {
    var ret = false;
    for (var i = 0; i < n; i++) { var c = arg(i); if (c === true) { return true; } if (c == null) { ret = null; } }
    return ret;
  },
  CASE: function (arg, n, inner) {
    var v = arg(0), hit = {};
    for (var i = 1; i < n - 1; i += 2) { if (inner(v, arg(i), hit, null) === hit) { return arg(i + 1); } }
    return arg(n - 1);
  }
};
if (moxygenSformulaInternals) {
  ['$$DIVIDE_NUMBER$$', 'MOD'].forEach(function (name) {
    var inner = moxygenSformulaInternals.context[name];
    moxygenSformulaInternals.context[name] = function (a, b) {
      if (moxygenStrict && a != null && b != null && Number(b.toString()) === 0) { throw new Error('moxygen-division-by-zero'); }
      return inner(a, b);
    };
  });
}
";
    }
}
