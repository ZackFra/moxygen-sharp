using global::System.Text.RegularExpressions;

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
        public FormulaBuilder withFormula(string formulaText) { formula = formulaText; return this; }
        public FormulaBuilder parseAsTemplate(bool isTemplate) { template = isTemplate; return this; }
        public FormulaBuilder treatNumericNullAsZero(bool treatNullNumberAsZero) { nullAsZero = treatNullNumberAsZero; return this; }

        public FormulaInstance build()
        {
            if (contextType != null || globals != null) return BuildExtended();
            if (objectName == null) throw new FormulaValidationException("Missing required parameter: type");
            if (returnType == null) throw new FormulaValidationException("Missing required parameter: returnType");
            if (string.IsNullOrWhiteSpace(formula)) throw new FormulaValidationException("Missing required parameter: formula");
            return new FormulaInstance(objectName, formula, returnType.Value, template, nullAsZero);
        }
    }

    public partial class FormulaInstance
    {
        private static readonly Regex Merge = new(@"\{!(.*?)\}", RegexOptions.Singleline);
        private readonly string objectName, template;
        private readonly FormulaReturnType returnType;
        private readonly global::System.Collections.Generic.List<FormulaDefinition> parts = new();

        internal FormulaInstance(string objectName, string formula, FormulaReturnType returnType, bool isTemplate, bool nullAsZero)
        {
            this.objectName = objectName;
            this.returnType = returnType;
            if (isTemplate)
            {
                template = formula;
                foreach (Match m in Merge.Matches(formula)) parts.Add(FormulaRuntime.CompileAdHoc(objectName, m.Groups[1].Value, DisplayType.STRING, nullAsZero));
                return;
            }

            var type = returnType switch
            {
                FormulaReturnType.INTEGER or FormulaReturnType.LONG or FormulaReturnType.DECIMAL or FormulaReturnType.DOUBLE => DisplayType.DOUBLE,
                FormulaReturnType.BOOLEAN => DisplayType.BOOLEAN,
                FormulaReturnType.TIME => DisplayType.TIME,
                FormulaReturnType.DATE => DisplayType.DATE,
                FormulaReturnType.DATETIME => DisplayType.DATETIME,
                _ => DisplayType.STRING
            };
            parts.Add(FormulaRuntime.CompileAdHoc(objectName, formula, type, nullAsZero));
        }

        public Set<string> getReferencedFields() => extended != null ? new(extended.Referenced) : new(parts.SelectMany(p => p.ReferencedFields).Where(f => !f.StartsWith('$')));

        public object evaluate(object contextObject)
        {
            if (extended != null) return extended.Run(contextObject);
            if (contextObject == null) throw new NullPointerException("Argument cannot be null.");
            if (contextObject is not SObject record || !string.Equals(record.ApiName, objectName, StringComparison.OrdinalIgnoreCase))
                throw new FormulaEvaluationException("Invalid context object. Expected " + objectName);
            if (template != null)
            {
                var i = 0;
                return Merge.Replace(template, _ => Convert.ToString(Run(parts[i++], record)) ?? "");
            }

            var value = Run(parts[0], record);
            if (value == null) return null;
            return returnType switch
            {
                FormulaReturnType.INTEGER => (int)decimal.Truncate(Convert.ToDecimal(value)),
                FormulaReturnType.LONG => (long)decimal.Truncate(Convert.ToDecimal(value)),
                FormulaReturnType.DOUBLE => Convert.ToDouble(value),
                FormulaReturnType.ID => string.IsNullOrEmpty(value.ToString()) ? null : Apex.System.ID.valueOf(value.ToString()),
                _ => value
            };
        }

        private static object Run(FormulaDefinition definition, SObject record)
        {
            var result = FormulaRuntime.EvaluateStrict(record, definition);
            if (!result.Supported) throw new FormulaEvaluationException("Could not evaluate formula: " + definition.Formula);
            return result.Value;
        }
    }
}

public static partial class FormulaRuntime
{
    internal static FormulaDefinition CompileAdHoc(string objectName, string text, DisplayType type, bool nullAsZero)
    {
        var formula = NormalizeFormula(text, objectName);
        var inputTypes = BuildInputTypes(objectName, formula);
        if (!SformulaHost.TryCompile(formula, inputTypes, nullAsZero, ReturnType(type), null, out var fields))
            throw InvalidFormula(text, formula, inputTypes, nullAsZero, type);
        return new FormulaDefinition
        {
            ObjectName = objectName,
            FieldName = "formulaEval:" + Guid.NewGuid().ToString("N"),
            Formula = formula,
            ResultType = type,
            TreatBlanksAsZero = nullAsZero,
            ReferencedFields = fields,
            InputTypes = inputTypes,
            Supported = true
        };
    }
}
