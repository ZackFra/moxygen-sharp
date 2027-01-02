using System.Text;
using System.Text.RegularExpressions;

namespace MoxygenSharp.Transpiler;

internal static class InlineSoqlSupport
{
    private const string Carrier = "MxSoqlBinds.carry";
    private static readonly Regex SelectStart = new(@"\G\[\s*select\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex SimpleBind = new(@"^[A-Za-z_][\w\.]*$", RegexOptions.Compiled);
    private static readonly Regex LegacyBind = new(@":\s*(\w[\w\.]*)", RegexOptions.Compiled);
    private static readonly Regex ArrayDeclaration = new(
        @"(?<![\w\.])(?<type>[A-Za-z_]\w*)\s*\[\s*\]\s*(?<name>[A-Za-z_]\w*)\s*(?=[=:]\s*\[\s*select\b)",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex QueryCall = new(@"\bSoql\.(?:query<(?<type>[\w\.]+)>|(?<agg>queryAggregate)|(?<count>countQuery))\(", RegexOptions.Compiled);
    private static readonly Regex MemberAccess = new(@"\G\s*(?<safe>\?)?\.\s*(?<member>@?\w+)\s*(?<call>\()?", RegexOptions.Compiled);

    private static readonly HashSet<string> ListMethods = new(StringComparer.OrdinalIgnoreCase)
    {
        "size", "isEmpty", "add", "addAll", "set", "clear", "contains", "indexOf", "remove", "clone", "deepClone",
        "sort", "toString", "iterator", "equals", "hashCode", "getSObjectType"
    };

    private static readonly HashSet<string> RecordMethods = new(StringComparer.OrdinalIgnoreCase)
    {
        "getSObject", "getSObjects", "getPopulatedFieldsAsMap", "isSet", "put", "putSObject", "addError",
        "hasErrors", "getErrors", "getOptions", "setOptions", "getQuickActionName", "isClone", "getCloneSourceId", "recalculateFormulas"
    };

    public static string Preprocess(string apex)
    {
        if (apex == null || apex.IndexOf('[') < 0 || apex.IndexOf("select", StringComparison.OrdinalIgnoreCase) < 0)
        {
            return apex;
        }

        var masked = SourceScanner.Mask(apex, false);
        apex = SourceScanner.Apply(apex, ArrayDeclaration.Matches(masked)
            .Select(m => (m.Index, m.Length, $"List<{m.Groups["type"].Value}> {m.Groups["name"].Value} "))
            .ToList());
        masked = SourceScanner.Mask(apex, false);

        var sb = new StringBuilder(apex.Length);
        var i = 0;
        while (i < apex.Length)
        {
            var open = masked.IndexOf('[', i);
            if (open < 0)
            {
                break;
            }

            sb.Append(apex, i, open - i);
            i = open;
            if (!SelectStart.Match(masked, open).Success)
            {
                sb.Append('[');
                i++;
                continue;
            }

            var close = SourceScanner.FindClose(masked, open);
            if (close < 0)
            {
                break;
            }

            sb.Append(CarryBinds(apex.Substring(open + 1, close - open - 1)));
            i = close + 1;

            // The upstream splitter treats a '[' right after a query as another query.
            var next = SourceScanner.NextNonSpace(masked, i);
            var safeAccess = MemberAccess.Match(masked, i);
            // A query result list is never null, so list access needs no null check.
            if (safeAccess.Success && safeAccess.Groups["safe"].Success && safeAccess.Groups["call"].Success)
            {
                var member = safeAccess.Groups["member"].Value;
                var argAt = SourceScanner.NextNonSpace(masked, safeAccess.Index + safeAccess.Length);
                if (ListMethods.Contains(member) || member.Equals("get", StringComparison.OrdinalIgnoreCase) && argAt < masked.Length && char.IsDigit(masked[argAt]))
                    i = safeAccess.Groups["safe"].Index + 1;
            }
            if (next < masked.Length && masked[next] == '[')
            {
                var end = SourceScanner.FindClose(masked, next);
                if (end > next)
                {
                    sb.Append(".get(").Append(apex, next + 1, end - next - 1).Append(')');
                    i = end + 1;
                }
            }
        }

        sb.Append(apex, i, apex.Length - i);
        return sb.ToString();
    }

    private static string CarryBinds(string query)
    {
        if (query.IndexOf(':') < 0)
        {
            return "[" + query + "]";
        }

        var masked = SourceScanner.Mask(query, false);
        var binds = new List<(int Start, int End, string Expr)>();
        for (var i = masked.IndexOf(':'); i >= 0 && i < masked.Length; i = masked.IndexOf(':', i))
        {
            var start = SourceScanner.NextNonSpace(masked, i + 1);
            var end = start < masked.Length && (char.IsLetter(masked[start]) || masked[start] is '_' or '(' or '\u0001')
                ? BindEnd(masked, start)
                : -1;
            if (end <= start)
            {
                i++;
                continue;
            }

            binds.Add((i, end, query.Substring(start, end - start)));
            i = end;
        }

        if (binds.Count == 0) return "[" + Wide4ACompat.HideColons(query, masked) + "]";
        if (binds.All(b => SimpleBind.IsMatch(b.Expr)) && LegacyBind.Matches(query).Count == binds.Count)
        {
            return "[" + query + "]";
        }

        var rewritten = new StringBuilder();
        var cursor = 0;
        for (var b = 0; b < binds.Count; b++)
        {
            rewritten.Append(query, cursor, binds[b].Start - cursor).Append(":mxbind").Append(b).Append(' ');
            cursor = binds[b].End;
        }

        rewritten.Append(query, cursor, query.Length - cursor);
        return $"{Carrier}([{rewritten}], {string.Join(", ", binds.Select(b => "(" + b.Expr + ")"))})";
    }

    // A bind expression may continue with arithmetic or concatenation.
    private static int BindEnd(string masked, int i)
    {
        var end = OperandEnd(masked, i);
        while (end > i && end < masked.Length)
        {
            var op = SourceScanner.NextNonSpace(masked, end);
            if (op >= masked.Length || masked[op] is not ('+' or '-' or '*' or '/')) break;
            var next = SourceScanner.NextNonSpace(masked, op + 1);
            if (next >= masked.Length || !(SourceScanner.IsIdent(masked[next]) || masked[next] is '(' or '\u0001')) break;
            var after = OperandEnd(masked, next);
            if (after <= next) break;
            end = after;
        }

        return end;
    }

    private static readonly Regex CastType = new(@"^\s*[A-Za-z_][\w.]*(?:\s*<[\w.<>,\s]*>)?(?:\s*\[\s*\])?\s*$", RegexOptions.Compiled);
    private static readonly Regex SoqlClause = new(@"^(?:and|or|order|group|having|limit|offset|with|for|using|all)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static int OperandEnd(string masked, int i)
    {
        if (masked[i] == '(')
        {
            var cast = Wide4ACompat.CastOperand(masked, i, SourceScanner.FindClose(masked, i));
            if (cast > 0) return OperandEnd(masked, cast);
            var open = i;
            i = SourceScanner.FindClose(masked, i) + 1;
            if (i <= 0) return -1;
            // `:(Id) row.get('Id')` casts the operand that follows.
            if (CastType.IsMatch(masked.Substring(open + 1, i - open - 2)))
            {
                var operand = SourceScanner.NextNonSpace(masked, i);
                if (operand < masked.Length && (masked[operand] is '(' or '\u0001' ||
                    (SourceScanner.IsIdent(masked[operand]) && !SoqlClause.IsMatch(masked.Substring(operand)))))
                    return OperandEnd(masked, operand);
            }
        }
        else if (masked[i] == '\u0001')
        {
            while (i < masked.Length && masked[i] == '\u0001') i++;
        }
        else
        {
            while (i < masked.Length && SourceScanner.IsIdent(masked[i])) i++;
        }

        while (i < masked.Length)
        {
            var c = masked[i];
            if (c is '(' or '[')
            {
                var close = SourceScanner.FindClose(masked, i);
                if (close < 0) return -1;
                i = close + 1;
            }
            else if (c == '.' || (c == '?' && i + 1 < masked.Length && masked[i + 1] == '.'))
            {
                i += c == '.' ? 1 : 2;
                while (i < masked.Length && SourceScanner.IsIdent(masked[i])) i++;
            }
            else
            {
                break;
            }
        }

        return i;
    }

    public static string Postprocess(string code, bool user = false)
    {
        if (code.Contains(Wide4ACompat.Colon, StringComparison.Ordinal)) code = code.Replace(Wide4ACompat.Colon, ":");
        if (user && code.Contains("Database.queryWithBinds(", StringComparison.Ordinal))
            code = Rewrite(code, new Regex(@"(?<![\w.])(?:System\.)?Database\.queryWithBinds\("), (text, masked, m) => (m.Index + m.Length, "Soql.dynamicQueryWithBinds("));
        if (user && code.Contains("Database.countQueryWithBinds(", StringComparison.Ordinal))
            code = Rewrite(code, new Regex(@"(?<![\w.])(?:System\.)?Database\.countQueryWithBinds\("), (text, masked, m) => (m.Index + m.Length, "Soql.dynamicCountWithBinds("));
        if (code.Contains("Database.query", StringComparison.Ordinal) || code.Contains("Soql.dynamicQueryWithBinds", StringComparison.Ordinal))
        {
            code = RewriteDynamicSingle(code);
            code = RewriteDynamicBatchLoops(code);
        }

        if (!code.Contains("Soql.", StringComparison.Ordinal))
        {
            return code;
        }

        code = RestoreBinds(code);
        code = RewriteLocators(code);
        code = RewriteBatchLoops(code);
        code = Rewrite(code, new Regex(@"\bDatabase\s*\.\s*(?:insert|update|upsert|delete|undelete)\s*\(\s*Soql\.query<(?<type>[\w\.]+)>\("), (text, masked, m) =>
        {
            var close = SourceScanner.FindClose(masked, m.Index + m.Length - 1);
            if (close < 0) return null;
            var after = SourceScanner.NextNonSpace(masked, close + 1);
            if (after >= masked.Length || masked[after] is not (',' or ')')) return null;
            return (m.Index + m.Length, m.Value.Replace("Soql.", $"(List<{m.Groups["type"].Value}>)Soql."));
        });
        return RewriteMemberAccess(code);
    }

    private static string RestoreBinds(string code)
    {
        return Rewrite(code, new Regex(Regex.Escape(Carrier) + @"\("), (text, masked, m) =>
        {
            var open = m.Index + m.Length - 1;
            var close = SourceScanner.FindClose(masked, open);
            if (close < 0) return null;
            var args = SourceScanner.SplitArgs(text.Substring(open + 1, close - open - 1), true);
            var call = QueryCall.Match(args[0]);
            if (!call.Success) return null;
            var inner = SourceScanner.SplitArgs(args[0].Substring(call.Length, args[0].Length - call.Length - 1), true);
            return (close + 1, call.Value + inner[0] + ", " + string.Join(", ", args.Skip(1)) + ")");
        });
    }

    private static string RewriteLocators(string code)
    {
        return Rewrite(code, new Regex(@"\bDatabase\s*\.\s*getQueryLocator\s*\(\s*Soql\.query<[\w\.]+>\(", RegexOptions.IgnoreCase), (text, masked, m) =>
        {
            var open = masked.IndexOf('(', m.Index);
            var close = SourceScanner.FindClose(masked, open);
            if (close < 0) return null;
            var args = SourceScanner.SplitArgs(text.Substring(open + 1, close - open - 1), true);
            var call = QueryCall.Match(args[0]);
            if (!call.Success || SourceScanner.FindClose(SourceScanner.Mask(args[0], true), call.Length - 1) != args[0].Length - 1 || args.Count > 2)
            {
                return null;
            }

            var inner = args[0].Substring(call.Length);
            return (close + 1, "Soql.queryLocator(" + (args.Count == 2 ? args[1] + ", " : "") + inner);
        });
    }

    private static string RewriteBatchLoops(string code)
    {
        return Rewrite(code, new Regex(@"foreach\s*\(\s*List<(?<target>[\w\.]+)>\s+@?\w+\s+in\s+(?=Soql\.)"), (text, masked, m) =>
        {
            var call = QueryCall.Match(text, m.Index + m.Length);
            if (!call.Success || call.Index != m.Index + m.Length || call.Groups["count"].Success) return null;
            var close = SourceScanner.FindClose(masked, call.Index + call.Length - 1);
            if (close < 0) return null;
            var after = SourceScanner.NextNonSpace(masked, close + 1);
            if (after >= masked.Length || masked[after] != ')') return null;
            var source = call.Groups["agg"].Success ? "AggregateResult" : call.Groups["type"].Value;
            var target = m.Groups["target"].Value;
            var query = text.Substring(call.Index, close - call.Index + 1);
            var wrapped = source == target ? $"Soql.batches({query})" : $"Soql.batchesAs<{target}, {source}>({query})";
            return (close + 1, m.Value + wrapped);
        });
    }

    private const string DynamicQuery = @"(?:Database\.query(?:WithBinds)?|Soql\.dynamicQueryWithBinds)\(";

    private static string RewriteDynamicSingle(string code)
    {
        return Rewrite(code, new Regex(@"(?<![\w\.<,])(?<type>[A-Z]\w*)\s+@?\w+\s*=\s*(?=" + DynamicQuery + ")"), (text, masked, m) =>
        {
            var start = m.Index + m.Length;
            var close = SourceScanner.FindClose(masked, masked.IndexOf('(', start));
            if (close < 0) return null;
            var after = SourceScanner.NextNonSpace(masked, close + 1);
            if (after >= masked.Length || masked[after] != ';') return null;
            return (close + 1, $"{m.Value}Soql.single<{m.Groups["type"].Value}>({text.Substring(start, close - start + 1)})");
        });
    }

    private static string RewriteDynamicBatchLoops(string code)
    {
        return Rewrite(code, new Regex(@"foreach\s*\(\s*List<(?<target>[\w\.]+)>\s+@?\w+\s+in\s+(?=" + DynamicQuery + ")"), (text, masked, m) =>
        {
            var start = m.Index + m.Length;
            var close = SourceScanner.FindClose(masked, masked.IndexOf('(', start));
            if (close < 0) return null;
            var after = SourceScanner.NextNonSpace(masked, close + 1);
            if (after >= masked.Length || masked[after] != ')') return null;
            return (close + 1, $"{m.Value}Soql.batchesAs<{m.Groups["target"].Value}, SObject>({text.Substring(start, close - start + 1)})");
        });
    }

    private static string RewriteMemberAccess(string code)
    {
        return Rewrite(code, QueryCall, (text, masked, m) =>
        {
            if (m.Groups["count"].Success) return null;
            var open = m.Index + m.Length - 1;
            var close = SourceScanner.FindClose(masked, open);
            if (close < 0) return null;
            var access = MemberAccess.Match(masked, close + 1);
            if (!access.Success) return null;

            var member = access.Groups["member"].Value;
            var safe = access.Groups["safe"].Success;
            var single = true;
            if (access.Groups["call"].Success)
            {
                if (member.Equals("clone", StringComparison.OrdinalIgnoreCase) && Wide24BCompat.TakesRecord(masked, m.Index))
                {
                    single = true;
                }
                else if (ListMethods.Contains(member))
                {
                    single = false;
                }
                else if (member.Equals("get", StringComparison.OrdinalIgnoreCase))
                {
                    var argOpen = access.Index + access.Length - 1;
                    var argClose = SourceScanner.FindClose(masked, argOpen);
                    var arg = argClose < 0 ? "" : text.Substring(argOpen + 1, argClose - argOpen - 1).Trim();
                    single = IsFieldArgument(arg, masked);
                }
                else
                {
                    single = RecordMethods.Contains(member);
                }
            }

            var inner = text.Substring(open, close - open + 1);
            if (!single)
            {
                // A query result list is never null, so list access needs no null check.
                return safe ? (access.Groups["member"].Index, "Soql." + m.Value.Substring(5) + inner + ".") : null;
            }

            var suffix = safe ? "OneOrNull" : "One";
            var head = m.Groups["agg"].Success ? "Soql.queryAggregate" + suffix : $"Soql.query{suffix}<{m.Groups["type"].Value}>";
            return (close + 1, "(" + head + inner + ")");
        });
    }

    private static bool IsFieldArgument(string arg, string masked)
    {
        if (arg.StartsWith('"') || arg.Contains("SchemaCatalog.") || Regex.IsMatch(arg, @"^[A-Z]\w*\.\w+$"))
        {
            return true;
        }

        return Regex.IsMatch(arg, @"^\w+$") && Regex.IsMatch(masked, $@"\b(string|SObjectField)\s+{arg}\b");
    }

    private static string Rewrite(string code, Regex pattern, Func<string, string, Match, (int End, string Text)?> replace)
    {
        if (!pattern.IsMatch(code))
        {
            return code;
        }

        var masked = SourceScanner.Mask(code, true);
        var sb = new StringBuilder(code.Length);
        var cursor = 0;
        for (var m = pattern.Match(masked); m.Success; m = pattern.Match(masked, cursor > m.Index ? cursor : m.Index + 1))
        {
            var result = replace(code, masked, m);
            if (result == null)
            {
                continue;
            }

            sb.Append(code, cursor, m.Index - cursor).Append(result.Value.Text);
            cursor = result.Value.End;
        }

        sb.Append(code, cursor, code.Length - cursor);
        return sb.ToString();
    }
}
