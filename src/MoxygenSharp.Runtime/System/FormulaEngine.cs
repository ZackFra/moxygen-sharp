using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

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
    public FormulaNode Tree { get; init; }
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
        if (record == null || definition == null || !definition.Supported || definition.Tree == null)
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
            var value = EvaluateNode(record, definition, definition.Tree);
            return FormulaEvaluation.Result(CoerceResult(value, definition));
        }
        catch (FormulaUnsupportedException)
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
            if (!record.isSet(referenced))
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

        var parsed = FormulaParser.Parse(describe.getCalculatedFormula());
        return new FormulaDefinition
        {
            ObjectName = objectName,
            FieldName = fieldName,
            Formula = describe.getCalculatedFormula(),
            ResultType = describe.getType(),
            TreatBlanksAsZero = describe.isFormulaTreatNullNumberAsZero(),
            Scale = describe.getScale(),
            ReferencedFields = parsed.ReferencedFields,
            Supported = parsed.Supported,
            Tree = parsed.Tree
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

    private static FormulaValue EvaluateNode(SObject record, FormulaDefinition definition, FormulaNode node)
    {
        switch (node)
        {
            case FormulaNode.Literal literal:
                return literal.Value;
            case FormulaNode.Field field:
                return ReadField(record, field.Name);
            case FormulaNode.Unary unary:
                var inner = EvaluateNode(record, definition, unary.Operand);
                if (unary.Operator == "+")
                {
                    return inner;
                }

                var number = NumericOperand(inner, definition);
                return number == null ? FormulaValue.Blank : FormulaValue.FromNumber(-number.Value);
            case FormulaNode.Binary binary:
                return EvaluateBinary(record, definition, binary);
            case FormulaNode.If conditional:
                var test = EvaluateNode(record, definition, conditional.Condition);
                return IsTrue(test)
                    ? EvaluateNode(record, definition, conditional.WhenTrue)
                    : EvaluateNode(record, definition, conditional.WhenFalse);
            default:
                throw new FormulaUnsupportedException();
        }
    }

    private static FormulaValue EvaluateBinary(SObject record, FormulaDefinition definition, FormulaNode.Binary binary)
    {
        var left = EvaluateNode(record, definition, binary.Left);
        var right = EvaluateNode(record, definition, binary.Right);
        return binary.Operator switch
        {
            "&" => FormulaValue.FromText(AsConcatText(left) + AsConcatText(right)),
            "+" => Arithmetic(left, right, definition, (a, b) => a + b),
            "-" => Arithmetic(left, right, definition, (a, b) => a - b),
            "*" => Arithmetic(left, right, definition, (a, b) => a * b),
            "/" => Divide(left, right, definition),
            "=" or "==" or "<>" or "!=" or "<" or ">" or "<=" or ">=" => Compare(left, right, binary.Operator),
            _ => throw new FormulaUnsupportedException()
        };
    }

    private static FormulaValue ReadField(SObject record, string fieldName)
    {
        var raw = record.get(fieldName);
        if (raw == null)
        {
            return FormulaValue.Blank;
        }

        if (raw is bool flag)
        {
            return FormulaValue.FromBool(flag);
        }

        if (raw is decimal or int or long or double or float)
        {
            return FormulaValue.FromNumber(Convert.ToDecimal(raw, CultureInfo.InvariantCulture));
        }

        if (raw is ID id)
        {
            return FormulaValue.FromText(id.ToString());
        }

        var text = Convert.ToString(raw, CultureInfo.InvariantCulture);
        var fieldType = Describe(record.ApiName, fieldName)?.getType();
        if (fieldType is DisplayType.DOUBLE or DisplayType.CURRENCY or DisplayType.PERCENT or DisplayType.INTEGER or DisplayType.LONG)
        {
            if (decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out var number))
            {
                return FormulaValue.FromNumber(number);
            }
        }

        if (fieldType == DisplayType.BOOLEAN && bool.TryParse(text, out var parsedFlag))
        {
            return FormulaValue.FromBool(parsedFlag);
        }

        return FormulaValue.FromText(text);
    }

    private static FormulaValue Arithmetic(FormulaValue left, FormulaValue right, FormulaDefinition definition, Func<decimal, decimal, decimal> op)
    {
        var a = NumericOperand(left, definition);
        var b = NumericOperand(right, definition);
        if (a == null || b == null)
        {
            return FormulaValue.Blank;
        }

        return FormulaValue.FromNumber(op(a.Value, b.Value));
    }

    private static FormulaValue Divide(FormulaValue left, FormulaValue right, FormulaDefinition definition)
    {
        var a = NumericOperand(left, definition);
        var b = NumericOperand(right, definition);
        if (a == null || b == null || b.Value == 0)
        {
            return FormulaValue.Blank;
        }

        return FormulaValue.FromNumber(a.Value / b.Value);
    }

    private static decimal? NumericOperand(FormulaValue value, FormulaDefinition definition)
    {
        if (value.IsBlank)
        {
            return definition.TreatBlanksAsZero ? 0 : null;
        }

        if (value.Kind == FormulaValueKind.Number)
        {
            return value.Number;
        }

        if (value.Kind == FormulaValueKind.Boolean)
        {
            return value.Flag ? 1 : 0;
        }

        if (decimal.TryParse(value.Text, NumberStyles.Number, CultureInfo.InvariantCulture, out var number))
        {
            return number;
        }

        throw new FormulaUnsupportedException();
    }

    private static FormulaValue Compare(FormulaValue left, FormulaValue right, string op)
    {
        int comparison;
        if (left.IsBlank && right.IsBlank)
        {
            comparison = 0;
        }
        else if (left.IsBlank || right.IsBlank)
        {
            if (op is "=" or "==" or "<>" or "!=")
            {
                var equal = false;
                return FormulaValue.FromBool(op is "=" or "==" ? equal : !equal);
            }

            comparison = left.IsBlank ? -1 : 1;
        }
        else if (IsNumeric(left) && IsNumeric(right))
        {
            comparison = ToNumber(left).CompareTo(ToNumber(right));
        }
        else
        {
            comparison = string.Compare(AsConcatText(left), AsConcatText(right), StringComparison.OrdinalIgnoreCase);
        }

        var result = op switch
        {
            "=" or "==" => comparison == 0,
            "<>" or "!=" => comparison != 0,
            "<" => comparison < 0,
            ">" => comparison > 0,
            "<=" => comparison <= 0,
            ">=" => comparison >= 0,
            _ => throw new FormulaUnsupportedException()
        };
        return FormulaValue.FromBool(result);
    }

    private static bool IsNumeric(FormulaValue value) =>
        value.Kind is FormulaValueKind.Number or FormulaValueKind.Boolean;

    private static decimal ToNumber(FormulaValue value) =>
        value.Kind == FormulaValueKind.Boolean ? (value.Flag ? 1 : 0) : value.Number;

    private static bool IsTrue(FormulaValue value)
    {
        if (value.IsBlank)
        {
            return false;
        }

        return value.Kind switch
        {
            FormulaValueKind.Boolean => value.Flag,
            FormulaValueKind.Number => value.Number != 0,
            FormulaValueKind.Text => !string.IsNullOrEmpty(value.Text),
            _ => false
        };
    }

    private static string AsConcatText(FormulaValue value)
    {
        if (value.IsBlank)
        {
            return string.Empty;
        }

        return value.Kind switch
        {
            FormulaValueKind.Text => value.Text ?? string.Empty,
            FormulaValueKind.Number => FormatNumber(value.Number),
            FormulaValueKind.Boolean => value.Flag ? "true" : "false",
            _ => string.Empty
        };
    }

    private static object CoerceResult(FormulaValue value, FormulaDefinition definition)
    {
        if (value.IsBlank)
        {
            return null;
        }

        return definition.ResultType switch
        {
            DisplayType.BOOLEAN => AsBool(value),
            DisplayType.DOUBLE or DisplayType.CURRENCY or DisplayType.PERCENT or DisplayType.INTEGER or DisplayType.LONG => AsNumber(value, definition),
            _ => AsText(value)
        };
    }

    private static object AsNumber(FormulaValue value, FormulaDefinition definition)
    {
        decimal number;
        if (value.Kind == FormulaValueKind.Number)
        {
            number = value.Number;
        }
        else if (value.Kind == FormulaValueKind.Boolean)
        {
            number = value.Flag ? 1 : 0;
        }
        else if (!decimal.TryParse(value.Text, NumberStyles.Number, CultureInfo.InvariantCulture, out number))
        {
            throw new FormulaUnsupportedException();
        }

        if (definition.Scale > 0)
        {
            number = global::System.Math.Round(number, definition.Scale, global::System.MidpointRounding.AwayFromZero);
        }

        return number;
    }

    private static object AsBool(FormulaValue value) => value.Kind switch
    {
        FormulaValueKind.Boolean => value.Flag,
        FormulaValueKind.Number => value.Number != 0,
        FormulaValueKind.Text => !string.IsNullOrEmpty(value.Text) && !string.Equals(value.Text, "false", StringComparison.OrdinalIgnoreCase),
        _ => false
    };

    private static object AsText(FormulaValue value) => value.Kind switch
    {
        FormulaValueKind.Text => value.Text,
        FormulaValueKind.Number => FormatNumber(value.Number),
        FormulaValueKind.Boolean => value.Flag ? "true" : "false",
        _ => null
    };

    private static string FormatNumber(decimal number) =>
        number.ToString("0.############################", CultureInfo.InvariantCulture);

    private sealed class FormulaUnsupportedException : Exception
    {
    }
}

internal enum FormulaValueKind
{
    Blank,
    Number,
    Text,
    Boolean
}

internal sealed class FormulaValue
{
    public FormulaValueKind Kind { get; init; }
    public decimal Number { get; init; }
    public string Text { get; init; }
    public bool Flag { get; init; }
    public bool IsBlank => Kind == FormulaValueKind.Blank;

    public static FormulaValue Blank => new() { Kind = FormulaValueKind.Blank };
    public static FormulaValue FromNumber(decimal number) => new() { Kind = FormulaValueKind.Number, Number = number };
    public static FormulaValue FromText(string text) => text == null ? Blank : new() { Kind = FormulaValueKind.Text, Text = text };
    public static FormulaValue FromBool(bool flag) => new() { Kind = FormulaValueKind.Boolean, Flag = flag };
}

internal abstract class FormulaNode
{
    public sealed class Literal : FormulaNode
    {
        public FormulaValue Value { get; init; }
    }

    public sealed class Field : FormulaNode
    {
        public string Name { get; init; }
    }

    public sealed class Unary : FormulaNode
    {
        public string Operator { get; init; }
        public FormulaNode Operand { get; init; }
    }

    public sealed class Binary : FormulaNode
    {
        public string Operator { get; init; }
        public FormulaNode Left { get; init; }
        public FormulaNode Right { get; init; }
    }

    public sealed class If : FormulaNode
    {
        public FormulaNode Condition { get; init; }
        public FormulaNode WhenTrue { get; init; }
        public FormulaNode WhenFalse { get; init; }
    }
}

internal sealed class FormulaParseResult
{
    public bool Supported { get; init; }
    public FormulaNode Tree { get; init; }
    public string[] ReferencedFields { get; init; }
}

internal sealed class FormulaParser
{
    private readonly string text;
    private readonly List<string> referenced = new();
    private int index;

    private FormulaParser(string text)
    {
        this.text = text ?? string.Empty;
    }

    public static FormulaParseResult Parse(string formula)
    {
        try
        {
            var parser = new FormulaParser(formula);
            var tree = parser.ParseExpression();
            if (!parser.AtEnd)
            {
                return Unsupported();
            }

            return new FormulaParseResult
            {
                Supported = true,
                Tree = tree,
                ReferencedFields = parser.referenced.Distinct(StringComparer.OrdinalIgnoreCase).ToArray()
            };
        }
        catch (FormulaParseException)
        {
            return Unsupported();
        }
    }

    private static FormulaParseResult Unsupported() => new()
    {
        Supported = false,
        Tree = null,
        ReferencedFields = Array.Empty<string>()
    };

    private bool AtEnd
    {
        get
        {
            Skip();
            return index >= text.Length;
        }
    }

    private FormulaNode ParseExpression() => ParseComparison();

    private FormulaNode ParseComparison()
    {
        var left = ParseConcat();
        var op = ReadComparisonOperator();
        if (op == null)
        {
            return left;
        }

        var right = ParseConcat();
        if (ReadComparisonOperator() != null)
        {
            throw new FormulaParseException();
        }

        return new FormulaNode.Binary { Operator = op, Left = left, Right = right };
    }

    private FormulaNode ParseConcat()
    {
        var left = ParseAdd();
        while (Match('&'))
        {
            left = new FormulaNode.Binary { Operator = "&", Left = left, Right = ParseAdd() };
        }

        return left;
    }

    private FormulaNode ParseAdd()
    {
        var left = ParseMul();
        while (true)
        {
            if (Match('+'))
            {
                left = new FormulaNode.Binary { Operator = "+", Left = left, Right = ParseMul() };
                continue;
            }

            if (Match('-'))
            {
                left = new FormulaNode.Binary { Operator = "-", Left = left, Right = ParseMul() };
                continue;
            }

            return left;
        }
    }

    private FormulaNode ParseMul()
    {
        var left = ParseUnary();
        while (true)
        {
            if (Match('*'))
            {
                left = new FormulaNode.Binary { Operator = "*", Left = left, Right = ParseUnary() };
                continue;
            }

            if (Match('/'))
            {
                left = new FormulaNode.Binary { Operator = "/", Left = left, Right = ParseUnary() };
                continue;
            }

            return left;
        }
    }

    private FormulaNode ParseUnary()
    {
        if (Match('+'))
        {
            return new FormulaNode.Unary { Operator = "+", Operand = ParseUnary() };
        }

        if (Match('-'))
        {
            return new FormulaNode.Unary { Operator = "-", Operand = ParseUnary() };
        }

        return ParsePrimary();
    }

    private FormulaNode ParsePrimary()
    {
        Skip();
        if (index >= text.Length)
        {
            throw new FormulaParseException();
        }

        if (Match('('))
        {
            var inner = ParseExpression();
            if (!Match(')'))
            {
                throw new FormulaParseException();
            }

            return inner;
        }

        if (Peek() is '"' or '\'')
        {
            return new FormulaNode.Literal { Value = FormulaValue.FromText(ReadString()) };
        }

        if (char.IsDigit(Peek()) || (Peek() == '.' && index + 1 < text.Length && char.IsDigit(text[index + 1])))
        {
            return new FormulaNode.Literal { Value = FormulaValue.FromNumber(ReadNumber()) };
        }

        var identifier = ReadIdentifier();
        if (identifier == null)
        {
            throw new FormulaParseException();
        }

        Skip();
        if (Peek() == '(')
        {
            if (!string.Equals(identifier, "IF", StringComparison.OrdinalIgnoreCase))
            {
                throw new FormulaParseException();
            }

            Match('(');
            var condition = ParseExpression();
            if (!Match(','))
            {
                throw new FormulaParseException();
            }

            var whenTrue = ParseExpression();
            if (!Match(','))
            {
                throw new FormulaParseException();
            }

            var whenFalse = ParseExpression();
            if (!Match(')'))
            {
                throw new FormulaParseException();
            }

            return new FormulaNode.If { Condition = condition, WhenTrue = whenTrue, WhenFalse = whenFalse };
        }

        if (Peek() == '.')
        {
            throw new FormulaParseException();
        }

        if (string.Equals(identifier, "TRUE", StringComparison.OrdinalIgnoreCase))
        {
            return new FormulaNode.Literal { Value = FormulaValue.FromBool(true) };
        }

        if (string.Equals(identifier, "FALSE", StringComparison.OrdinalIgnoreCase))
        {
            return new FormulaNode.Literal { Value = FormulaValue.FromBool(false) };
        }

        if (string.Equals(identifier, "NULL", StringComparison.OrdinalIgnoreCase))
        {
            return new FormulaNode.Literal { Value = FormulaValue.Blank };
        }

        referenced.Add(identifier);
        return new FormulaNode.Field { Name = identifier };
    }

    private string ReadComparisonOperator()
    {
        if (Match("<>") || Match("!=") || Match("<=") || Match(">=") || Match("=="))
        {
            return text.Substring(index - 2, 2);
        }

        if (Match('<') || Match('>') || Match('='))
        {
            return text.Substring(index - 1, 1);
        }

        return null;
    }

    private string ReadIdentifier()
    {
        Skip();
        if (index >= text.Length || !(char.IsLetter(text[index]) || text[index] == '_'))
        {
            return null;
        }

        var start = index;
        index++;
        while (index < text.Length && (char.IsLetterOrDigit(text[index]) || text[index] == '_'))
        {
            index++;
        }

        return text.Substring(start, index - start);
    }

    private string ReadString()
    {
        var quote = text[index++];
        var builder = new global::System.Text.StringBuilder();
        while (index < text.Length)
        {
            var ch = text[index++];
            if (ch == quote)
            {
                if (index < text.Length && text[index] == quote)
                {
                    builder.Append(quote);
                    index++;
                    continue;
                }

                return builder.ToString();
            }

            builder.Append(ch);
        }

        throw new FormulaParseException();
    }

    private decimal ReadNumber()
    {
        var start = index;
        while (index < text.Length && (char.IsDigit(text[index]) || text[index] == '.'))
        {
            index++;
        }

        var raw = text.Substring(start, index - start);
        if (!decimal.TryParse(raw, NumberStyles.Number, CultureInfo.InvariantCulture, out var number))
        {
            throw new FormulaParseException();
        }

        return number;
    }

    private void Skip()
    {
        while (index < text.Length)
        {
            if (char.IsWhiteSpace(text[index]))
            {
                index++;
                continue;
            }

            if (index + 1 < text.Length && text[index] == '/' && text[index + 1] == '*')
            {
                var end = text.IndexOf("*/", index + 2, StringComparison.Ordinal);
                if (end < 0)
                {
                    throw new FormulaParseException();
                }

                index = end + 2;
                continue;
            }

            break;
        }
    }

    private char Peek()
    {
        Skip();
        return index < text.Length ? text[index] : '\0';
    }

    private bool Match(char ch)
    {
        Skip();
        if (index >= text.Length || text[index] != ch)
        {
            return false;
        }

        index++;
        return true;
    }

    private bool Match(string token)
    {
        Skip();
        if (index + token.Length > text.Length || string.Compare(text, index, token, 0, token.Length, StringComparison.Ordinal) != 0)
        {
            return false;
        }

        index += token.Length;
        return true;
    }

    private sealed class FormulaParseException : Exception
    {
    }
}
