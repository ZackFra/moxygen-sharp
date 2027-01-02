using System.Globalization;
using System.Text.RegularExpressions;

namespace Apex.System;

// Compiles approval entry criteria and field update formulas for the shared
// formula engine.
public static partial class FormulaRuntime
{
    internal static FormulaDefinition CompileFieldUpdate(string objectName, string name, string source, DescribeFieldResult target)
    {
        var formula = NormalizeFormula(source, objectName);
        var inputTypes = BuildInputTypes(objectName, formula);
        var type = target.getType();
        string[] fields = null;
        var compiled = !string.IsNullOrWhiteSpace(formula) &&
            SformulaHost.TryCompile(formula, inputTypes, true, ReturnType(type), ScaleOption(target.InternalScale), out fields);
        return new FormulaDefinition
        {
            ObjectName = objectName,
            FieldName = "fieldUpdate:" + name,
            Formula = formula,
            ResultType = type,
            TreatBlanksAsZero = true,
            Scale = target.InternalScale,
            ReferencedFields = compiled ? fields : Array.Empty<string>(),
            InputTypes = inputTypes,
            Supported = compiled
        };
    }

    internal static string CriteriaFormula(string objectName, IReadOnlyList<(string Field, string Operation, string Value)> items, string booleanFilter)
    {
        var parts = items.Select(item => CriteriaItem(objectName, item.Field, item.Operation, item.Value)).ToList();
        if (parts.Count == 0)
        {
            return null;
        }

        if (string.IsNullOrWhiteSpace(booleanFilter))
        {
            return Combine("AND", parts);
        }

        var tokens = Regex.Matches(booleanFilter, @"\d+|[A-Za-z]+|[()]").Select(match => match.Value.ToUpperInvariant()).ToList();
        var position = 0;
        var result = FilterOr(tokens, ref position, parts);
        return position == tokens.Count ? result : null;
    }

    private static string FilterOr(global::System.Collections.Generic.List<string> tokens, ref int position, global::System.Collections.Generic.List<string> parts)
    {
        var terms = new global::System.Collections.Generic.List<string> { FilterAnd(tokens, ref position, parts) };
        while (position < tokens.Count && tokens[position] == "OR")
        {
            position++;
            terms.Add(FilterAnd(tokens, ref position, parts));
        }

        return terms.Contains(null) ? null : Combine("OR", terms);
    }

    private static string FilterAnd(global::System.Collections.Generic.List<string> tokens, ref int position, global::System.Collections.Generic.List<string> parts)
    {
        var terms = new global::System.Collections.Generic.List<string> { FilterTerm(tokens, ref position, parts) };
        while (position < tokens.Count && tokens[position] == "AND")
        {
            position++;
            terms.Add(FilterTerm(tokens, ref position, parts));
        }

        return terms.Contains(null) ? null : Combine("AND", terms);
    }

    private static string FilterTerm(global::System.Collections.Generic.List<string> tokens, ref int position, global::System.Collections.Generic.List<string> parts)
    {
        if (position >= tokens.Count)
        {
            return null;
        }

        var token = tokens[position++];
        if (token == "NOT")
        {
            var inner = FilterTerm(tokens, ref position, parts);
            return inner == null ? null : "NOT(" + inner + ")";
        }

        if (token == "(")
        {
            var inner = FilterOr(tokens, ref position, parts);
            if (position >= tokens.Count || tokens[position++] != ")")
            {
                return null;
            }

            return inner;
        }

        return int.TryParse(token, out var index) && index >= 1 && index <= parts.Count ? parts[index - 1] : null;
    }

    private static string Combine(string function, global::System.Collections.Generic.List<string> terms) =>
        terms.Count == 1 ? terms[0] : function + "(" + string.Join(", ", terms) + ")";

    private static string CriteriaItem(string objectName, string field, string operation, string value)
    {
        var path = (field ?? string.Empty).Trim();
        var dot = path.IndexOf('.');
        var current = objectName;
        if (dot > 0)
        {
            var head = path.Substring(0, dot);
            if (string.Equals(head, objectName, StringComparison.OrdinalIgnoreCase))
            {
                path = path.Substring(dot + 1);
            }
            else if (string.Equals(head, "User", StringComparison.OrdinalIgnoreCase))
            {
                path = "$User" + path.Substring(dot);
            }
            else if (string.Equals(head, "UserRole", StringComparison.OrdinalIgnoreCase))
            {
                path = "$UserRole" + path.Substring(dot);
            }
        }

        var segments = path.Split('.');
        if (path.StartsWith("$"))
        {
            current = segments[0].Substring(1);
        }

        for (var i = 0; i < segments.Length - 1; i++)
        {
            if (segments[i].StartsWith("$"))
            {
                continue;
            }

            if (TryRelationship(current, segments[i], out var relationship, out var targets) ||
                (segments[i].EndsWith("__c", StringComparison.OrdinalIgnoreCase) &&
                 TryRelationship(current, segments[i].Substring(0, segments[i].Length - 3) + "__r", out relationship, out targets)))
            {
                segments[i] = relationship;
                current = targets[0];
            }
        }

        path = string.Join(".", segments);
        var type = Describe(current, segments[^1])?.getType() ?? DisplayType.STRING;
        var op = (operation ?? "equals").Trim().ToLowerInvariant();
        var negated = op is "notequal" or "notcontain" or "excludes";
        var positive = op switch { "notequal" => "equals", "notcontain" => "contains", "excludes" => "includes", _ => op };

        var values = string.IsNullOrEmpty(value) ? new[] { string.Empty } : value.Split(',').Select(v => v.Trim()).ToArray();
        if (type is DisplayType.DOUBLE or DisplayType.INTEGER or DisplayType.LONG or DisplayType.CURRENCY &&
            Regex.IsMatch(value ?? string.Empty, @"^[^\d,]*-?\d{1,3}(,\d{3})+(\.\d+)?$"))
        {
            values = new[] { value.Trim() };
        }
        var terms = new global::System.Collections.Generic.List<string>();
        foreach (var single in values)
        {
            var term = CriteriaTerm(path, type, positive, single);
            if (term == null)
            {
                return null;
            }

            terms.Add(term);
        }

        var combined = Combine("OR", terms);
        return negated ? "NOT(" + combined + ")" : combined;
    }

    private static string CriteriaTerm(string path, DisplayType type, string op, string value)
    {
        var comparison = op switch
        {
            "equals" => "=",
            "lessthan" => "<",
            "greaterthan" => ">",
            "lessorequal" => "<=",
            "greaterorequal" => ">=",
            _ => null
        };

        if (type == DisplayType.BOOLEAN)
        {
            var flag = value is "1" || string.Equals(value, "true", StringComparison.OrdinalIgnoreCase);
            return op != "equals" ? null : flag ? path : "NOT(" + path + ")";
        }

        if (type is DisplayType.DOUBLE or DisplayType.INTEGER or DisplayType.LONG or DisplayType.CURRENCY or DisplayType.PERCENT)
        {
            if (value.Length == 0)
            {
                return op == "equals" ? "ISBLANK(" + path + ")" : null;
            }

            var number = Regex.Replace(value, @"^[A-Za-z$€£%\s]+|%$", string.Empty);
            return comparison == null || !decimal.TryParse(number, NumberStyles.Number, CultureInfo.InvariantCulture, out var parsed)
                ? null
                : path + " " + comparison + " " + parsed.ToString(CultureInfo.InvariantCulture);
        }

        if (type is DisplayType.DATE or DisplayType.DATETIME)
        {
            if (value.Length == 0)
            {
                return op == "equals" ? "ISBLANK(" + path + ")" : null;
            }

            var upper = value.ToUpperInvariant();
            string literal;
            if (upper == "TODAY") literal = "TODAY()";
            else if (upper == "YESTERDAY") literal = "(TODAY() - 1)";
            else if (upper == "TOMORROW") literal = "(TODAY() + 1)";
            else if (DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal, out var date))
                literal = "DATE(" + date.Year + ", " + date.Month + ", " + date.Day + ")";
            else return null;

            var left = type == DisplayType.DATETIME ? "DATEVALUE(" + path + ")" : path;
            return comparison == null ? null : left + " " + comparison + " " + literal;
        }

        if (type == DisplayType.MULTIPICKLIST)
        {
            return op switch
            {
                "includes" => Combine("AND", value.Split(';').Select(v => "INCLUDES(" + path + ", " + Literal(v.Trim()) + ")").ToList()),
                "equals" when value.Length == 0 => "ISBLANK(" + path + ")",
                _ => null
            };
        }

        var text = path;
        if (type == DisplayType.PICKLIST)
        {
            if (op == "equals")
            {
                return "ISPICKVAL(" + path + ", " + Literal(value) + ")";
            }

            text = "TEXT(" + path + ")";
        }
        else if (type is DisplayType.ID or DisplayType.REFERENCE)
        {
            if (op == "equals" && value.Length == 0)
            {
                return "ISBLANK(" + path + ")";
            }

            var id = value.Length is 15 or 18 ? ID.valueOf(value).ToString() : value;
            return op == "equals" ? "CASESAFEID(" + path + ") = " + Literal(id) : null;
        }

        if (op == "equals" && value.Length == 0)
        {
            return "ISBLANK(" + text + ")";
        }

        var lowered = "LOWER(" + text + ")";
        var expected = Literal(value.ToLowerInvariant());
        return op switch
        {
            "contains" => "CONTAINS(" + lowered + ", " + expected + ")",
            "startswith" => "BEGINS(" + lowered + ", " + expected + ")",
            _ => comparison == null ? null : lowered + " " + comparison + " " + expected
        };
    }

    private static string Literal(string value) => "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
}
