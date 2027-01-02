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
    public bool IsField { get; init; }
    public string[] ReferencedFields { get; init; }
    public Dictionary<string, object> InputTypes { get; init; }
    public bool Supported { get; init; }
}

internal readonly struct FormulaEvaluation
{
    public bool Supported { get; init; }
    public object Value { get; init; }

    public static FormulaEvaluation Unsupported => new() { Supported = false, Value = null };
    public static FormulaEvaluation Result(object value) => new() { Supported = true, Value = value };
}

public static partial class FormulaRuntime
{
    [ThreadStatic]
    private static HashSet<string> evaluating;

    private static readonly Dictionary<string, FormulaDefinition> Definitions = new(StringComparer.OrdinalIgnoreCase);

    public static bool IsCalculated(string objectName, string fieldName) =>
        Describe(objectName, fieldName)?.isCalculated() == true;

    public static object Read(SObject record, string fieldName)
    {
        if (record == null || string.IsNullOrWhiteSpace(fieldName))
        {
            return null;
        }

        if (record.MissingParent) return null;

        if (RollupRuntime.IsRollup(record.ApiName, fieldName))
        {
            return RollupRuntime.Read(record, fieldName);
        }

        var definition = Definition(record.ApiName, fieldName);
        if (definition == null)
        {
            return record.GetStoredField(fieldName);
        }

        if (KeepsRecalculated(record, fieldName) || record.isSet(fieldName) && MissingReferencedInputs(record, definition))
        {
            return record.GetStoredField(fieldName);
        }

        var evaluation = Evaluate(record, definition);
        if (!evaluation.Supported)
        {
            return record.isSet(fieldName) ? record.GetStoredField(fieldName) : null;
        }

        return record.QueriedFormula(evaluation.Value);
    }

    public static void Apply(List<SObject> rows)
    {
        if (rows == null)
        {
            return;
        }

        string lastType = null;
        var lastHasCalculated = true;
        foreach (var row in rows)
        {
            if (row == null)
            {
                continue;
            }

            if (lastType == null || lastType != row.ApiName)
            {
                lastType = row.ApiName;
                lastHasCalculated = HasCalculatedFields(row);
            }

            if (lastHasCalculated)
            {
                Apply(row);
            }
        }
    }

    private static bool HasCalculatedFields(SObject row)
    {
        var fields = row.getSObjectType()?.getDescribe()?.fields?.getMap();
        if (fields == null)
        {
            return false;
        }

        foreach (var name in fields.keySet())
        {
            if (fields.get(name)?.getDescribe()?.isCalculated() == true)
            {
                return true;
            }
        }

        return false;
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

            if (describe.IsRollup())
            {
                row.put(describe.getName(), RollupRuntime.Read(source, describe.getName()));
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
                row.put(describe.getName(), evaluation.Value is Datetime stamp ? stamp.WholeSecond() : evaluation.Value);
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
            if (SformulaHost.Strict && !(SformulaHost.Recalculating && definition.IsField) && !definition.FieldName.StartsWith("formulaEval:", StringComparison.Ordinal)) ((Dictionary<string, object>)request)["strict"] = false;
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
            if (IsGlobalPath(referenced))
            {
                continue;
            }

            if (referenced.Contains('.'))
            {
                var relationshipName = referenced.Substring(0, referenced.IndexOf('.'));
                var lookupField = LookupFieldName(record.ApiName, relationshipName);
                if (record.isSet(lookupField) || LoadRelated(record, relationshipName) != null)
                {
                    continue;
                }

                return true;
            }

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
        if (describe?.isCalculated() != true || describe.IsRollup())
        {
            return null;
        }

        var cacheKey = objectName + "." + describe.getName();
        if (Definitions.TryGetValue(cacheKey, out var cached))
        {
            return cached;
        }

        var formula = NormalizeFormula(describe.getCalculatedFormula(), objectName);
        var inputTypes = FieldInputTypes(objectName, formula, describe.isFormulaTreatNullNumberAsZero());
        var compiled = SformulaHost.TryCompile(formula, inputTypes, describe.isFormulaTreatNullNumberAsZero(), ReturnType(describe.getType()), ScaleOption(describe.InternalScale), out var fields);
        var definition = new FormulaDefinition
        {
            ObjectName = objectName,
            FieldName = fieldName,
            Formula = formula,
            ResultType = describe.getType(),
            TreatBlanksAsZero = describe.isFormulaTreatNullNumberAsZero(),
            Scale = describe.InternalScale,
            IsField = true,
            ReferencedFields = fields,
            InputTypes = inputTypes,
            Supported = compiled
        };
        Definitions[cacheKey] = definition;
        return definition;
    }

    private static DescribeFieldResult Describe(string objectName, string fieldName)
    {
        if (string.IsNullOrWhiteSpace(objectName) || string.IsNullOrWhiteSpace(fieldName))
        {
            return null;
        }

        return SchemaCatalog.GetType(objectName)?.getDescribe()?.fields?.getMap()?.get(fieldName)?.getDescribe();
    }

    private static Dictionary<string, object> BuildInputTypes(string objectName, string formula = null)
    {
        var types = FieldTypes(objectName);
        foreach (var path in FieldPaths(formula))
        {
            AddPathTypes(types, objectName, path);
        }

        return types;
    }

    private static void AddGlobalPathTypes(Dictionary<string, object> types, string path)
    {
        var parts = path.Split('.');
        if (parts.Length < 2 || !TryGlobalObject(parts[0], out var globalName))
        {
            return;
        }

        if (!types.TryGetValue(globalName, out var existing) || existing is not Dictionary<string, object> globalType)
        {
            globalType = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["type"] = "object",
                ["sobject"] = globalName,
                ["properties"] = GlobalFieldTypes(globalName)
            };
            types[globalName] = globalType;
        }

        var properties = globalType["properties"] as Dictionary<string, object>;
        if (properties == null)
        {
            return;
        }

        var member = parts[parts.Length - 1];
        if (string.Equals(globalName, "$User", StringComparison.Ordinal))
        {
            var fieldName = CanonicalUserField(member);
            if (!properties.ContainsKey(fieldName))
            {
                properties[fieldName] = UserMemberType(fieldName);
            }

            return;
        }

        if (string.Equals(globalName, "$Label", StringComparison.Ordinal))
        {
            var labelName = CanonicalLabelName(member);
            properties[labelName] = new Dictionary<string, object> { ["type"] = "string" };
            return;
        }

        if (string.Equals(globalName, "$Setup", StringComparison.Ordinal))
        {
            AddSetupPathTypes(globalType, parts);
            return;
        }

        if (IsSyntheticGlobal(globalName))
        {
            var syntheticField = CanonicalSyntheticGlobalField(globalName, member);
            if (!properties.ContainsKey(syntheticField))
            {
                properties[syntheticField] = GlobalMemberType(globalName, syntheticField);
            }

            return;
        }

        var globalField = CanonicalGlobalField(globalName, member);
        if (!properties.ContainsKey(globalField))
        {
            properties[globalField] = GlobalMemberType(globalName, globalField);
        }
    }

    private static Dictionary<string, object> GlobalFieldTypes(string globalName)
    {
        if (string.Equals(globalName, "$User", StringComparison.Ordinal))
        {
            return UserFieldTypes();
        }

        if (string.Equals(globalName, "$Setup", StringComparison.Ordinal)
            || IsSyntheticGlobal(globalName))
        {
            return new Dictionary<string, object>(StringComparer.Ordinal);
        }

        return TryGlobalSObject(globalName, out var objectName)
            ? FieldTypes(objectName)
            : new Dictionary<string, object>(StringComparer.Ordinal);
    }

    private static Dictionary<string, object> GlobalMemberType(string globalName, string fieldName)
    {
        if (string.Equals(globalName, "$System", StringComparison.Ordinal)
            && string.Equals(fieldName, "OriginDateTime", StringComparison.Ordinal))
        {
            return new Dictionary<string, object> { ["type"] = "datetime" };
        }

        if (string.Equals(globalName, "$Permission", StringComparison.Ordinal))
        {
            return new Dictionary<string, object> { ["type"] = "boolean" };
        }

        if (!TryGlobalSObject(globalName, out var objectName))
        {
            return new Dictionary<string, object> { ["type"] = "string" };
        }

        var describe = FieldDescribe(objectName, fieldName);
        return describe == null
            ? new Dictionary<string, object> { ["type"] = "string" }
            : FieldType(describe);
    }

    private static Dictionary<string, object> UserFieldTypes()
    {
        var types = FieldTypes("User");
        types["UserType"] = new Dictionary<string, object> { ["type"] = "string" };
        types["UITheme"] = new Dictionary<string, object> { ["type"] = "string" };
        types["UIThemeDisplayed"] = new Dictionary<string, object> { ["type"] = "string" };
        return types;
    }

    private static Dictionary<string, object> UserMemberType(string fieldName)
    {
        var describe = UserFieldDescribe(fieldName);
        return describe == null
            ? new Dictionary<string, object> { ["type"] = "string" }
            : FieldType(describe);
    }

    private static Dictionary<string, object> FieldTypes(string objectName)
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

    private static void AddPathTypes(Dictionary<string, object> types, string objectName, string path)
    {
        if (types == null || string.IsNullOrWhiteSpace(path) || !path.Contains('.'))
        {
            return;
        }

        if (IsGlobalPath(path))
        {
            AddGlobalPathTypes(types, path);
            return;
        }

        var parts = path.Split('.');
        var currentTypes = types;
        var currentTargets = new[] { objectName };
        for (var index = 0; index < parts.Length; index++)
        {
            var part = parts[index];
            if (index == parts.Length - 1)
            {
                var field = FieldDescribeOnAny(currentTargets, part);
                if (field != null)
                {
                    currentTypes[field.getName()] = FieldType(field);
                }

                return;
            }

            if (!TryRelationshipOnAny(currentTargets, part, out var relationshipName, out var nextTargets)
                && !TryTypeQualifier(currentTargets, part, out relationshipName, out nextTargets))
            {
                return;
            }

            if (!currentTypes.TryGetValue(relationshipName, out var existing) || existing is not Dictionary<string, object> relationshipType)
            {
                relationshipType = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["type"] = "object",
                    ["sobject"] = nextTargets.Length == 1 ? nextTargets[0] : "Name",
                    ["properties"] = UnionFieldTypes(nextTargets)
                };
                currentTypes[relationshipName] = relationshipType;
            }
            else if (relationshipType["properties"] is Dictionary<string, object> existingProperties)
            {
                foreach (var pair in UnionFieldTypes(nextTargets))
                {
                    if (!existingProperties.ContainsKey(pair.Key))
                    {
                        existingProperties[pair.Key] = pair.Value;
                    }
                }
            }

            currentTypes = relationshipType["properties"] as Dictionary<string, object>;
            if (currentTypes == null)
            {
                return;
            }

            currentTargets = nextTargets;
        }
    }

    private static Dictionary<string, object> UnionFieldTypes(string[] objectNames)
    {
        var types = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var objectName in objectNames ?? Array.Empty<string>())
        {
            foreach (var pair in FieldTypes(objectName))
            {
                if (!types.ContainsKey(pair.Key))
                {
                    types[pair.Key] = pair.Value;
                }
            }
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
                ["precision"] = describe.InternalPrecision,
                ["scale"] = describe.InternalScale
            },
            DisplayType.CURRENCY => new Dictionary<string, object>
            {
                ["type"] = "currency",
                ["precision"] = describe.InternalPrecision,
                ["scale"] = describe.InternalScale
            },
            DisplayType.PERCENT => new Dictionary<string, object>
            {
                ["type"] = "percent",
                ["precision"] = describe.InternalPrecision,
                ["scale"] = describe.InternalScale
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
            ["formula"] = ApplyRuntimeClock(definition.Formula),
            ["blankAsZero"] = definition.TreatBlanksAsZero,
            ["returnType"] = ReturnType(definition.ResultType),
            ["scale"] = ScaleOption(definition.Scale),
            ["inputTypes"] = definition.InputTypes ?? BuildInputTypes(definition.ObjectName, definition.Formula),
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
            if (IsGlobalPath(referenced))
            {
                AddGlobalContext(context, referenced);
                continue;
            }

            if (referenced.Contains('.'))
            {
                AddRelatedContext(context, record, referenced);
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

    // sformula expects nested relationship objects, for example
    // { "Account__r": { "Name": "Acme" } }. A missing parent is supplied as
    // null so related fields stay blank, matching Salesforce formula blanks.
    private static void AddRelatedContext(Dictionary<string, object> context, SObject record, string path)
    {
        var parts = path.Split('.');
        if (parts.Length < 2)
        {
            return;
        }

        var currentContext = context;
        var currentRecord = record;
        for (var index = 0; index < parts.Length - 1; index++)
        {
            var relationshipName = CanonicalRelationshipName(currentRecord?.ApiName, parts[index]) ?? parts[index];
            var related = LoadRelated(currentRecord, relationshipName);
            if (related == null && TryBindTypeQualifier(currentRecord, parts[index], out var typeName))
            {
                relationshipName = typeName;
                related = currentRecord;
            }

            if (related == null)
            {
                if (AddMissingParentFormula(currentContext, currentRecord, relationshipName, parts, index)) return;
                var missingName = CanonicalTypeName(parts[index]) ?? relationshipName;
                if (!currentContext.ContainsKey(missingName))
                {
                    currentContext[missingName] = null;
                }

                return;
            }

            if (!currentContext.TryGetValue(relationshipName, out var existing) || existing is not Dictionary<string, object> nested)
            {
                nested = new Dictionary<string, object>(StringComparer.Ordinal);
                currentContext[relationshipName] = nested;
            }

            currentContext = nested;
            currentRecord = related;
        }

        var fieldName = parts[parts.Length - 1];
        var describe = FieldDescribe(currentRecord?.ApiName, fieldName);
        if (describe == null || currentRecord == null)
        {
            return;
        }

        var raw = describe.isCalculated()
            ? FormulaRuntime.Read(currentRecord, describe.getName())
            : currentRecord.GetStoredField(describe.getName());
        currentContext[describe.getName()] = ContextValue(raw, describe.getType());
    }

    // sformula does not provide $-prefixed globals, but callers can pass them as
    // nested context objects such as { "$User": { "FirstName": "Local" } }.
    private static void AddGlobalContext(Dictionary<string, object> context, string path)
    {
        var parts = path.Split('.');
        if (parts.Length < 2 || !TryGlobalObject(parts[0], out var globalName))
        {
            return;
        }

        if (context.TryGetValue(globalName, out var existing) && existing == null)
        {
            return;
        }

        if (existing is not Dictionary<string, object> nested)
        {
            nested = new Dictionary<string, object>(StringComparer.Ordinal);
            context[globalName] = nested;
        }

        var member = parts[parts.Length - 1];
        if (string.Equals(globalName, "$User", StringComparison.Ordinal))
        {
            var fieldName = CanonicalUserField(member);
            var describe = UserFieldDescribe(fieldName);
            var raw = CurrentUserValue(fieldName);
            nested[fieldName] = ContextValue(raw, describe?.getType() ?? DisplayType.STRING);
            return;
        }

        if (string.Equals(globalName, "$Label", StringComparison.Ordinal))
        {
            var labelName = CanonicalLabelName(member);
            nested[labelName] = CurrentLabelValue(labelName);
            return;
        }

        if (string.Equals(globalName, "$Setup", StringComparison.Ordinal))
        {
            AddSetupContext(nested, parts);
            return;
        }

        if (IsSyntheticGlobal(globalName))
        {
            var syntheticField = CanonicalSyntheticGlobalField(globalName, member);
            nested[syntheticField] = ContextValue(SyntheticGlobalValue(globalName, syntheticField), SyntheticGlobalDisplayType(globalName, syntheticField));
            return;
        }

        var globalField = CanonicalGlobalField(globalName, member);
        var record = LoadGlobalRecord(globalName);
        if (record == null)
        {
            var fallback = FallbackGlobalValue(globalName, globalField);
            if (fallback == null && string.Equals(globalName, "$UserRole", StringComparison.Ordinal))
            {
                context[globalName] = null;
                return;
            }

            var fallbackDescribe = TryGlobalSObject(globalName, out var fallbackObject)
                ? FieldDescribe(fallbackObject, globalField)
                : null;
            nested[globalField] = ContextValue(fallback, fallbackDescribe?.getType() ?? DisplayType.STRING);
            return;
        }

        var globalDescribe = FieldDescribe(record.ApiName, globalField);
        var globalRaw = globalDescribe?.isCalculated() == true
            ? FormulaRuntime.Read(record, globalDescribe.getName())
            : record.GetStoredField(globalDescribe?.getName() ?? globalField) ?? record.Peek(globalField);
        nested[globalField] = ContextValue(globalRaw, globalDescribe?.getType() ?? DisplayType.STRING);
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

        if (raw is Time time)
        {
            return time.toString();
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
        formula = Wide9ACompat.EscapeInnerQuotes(formula);
        if (string.IsNullOrEmpty(formula))
        {
            return formula;
        }

        formula = Wide9BCompat.ActivityFormula(formula, objectName);
        formula = Wide15BRewrite(formula, objectName);
        var output = new global::System.Text.StringBuilder(formula.Length);
        var index = 0;
        var pathObject = objectName;
        var pathTargets = new[] { objectName };
        var afterDot = false;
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

                pathObject = objectName;
                pathTargets = new[] { objectName };
                afterDot = false;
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

                var nextIsCall = lookahead < formula.Length && formula[lookahead] == '(';
                var nextIsDot = lookahead < formula.Length && formula[lookahead] == '.';
                if (nextIsCall)
                {
                    output.Append(identifier.ToUpperInvariant());
                    pathObject = objectName;
                    pathTargets = new[] { objectName };
                    afterDot = false;
                }
                else if (string.Equals(identifier, "TRUE", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(identifier, "FALSE", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(identifier, "NULL", StringComparison.OrdinalIgnoreCase))
                {
                    output.Append(identifier.ToUpperInvariant());
                    pathObject = objectName;
                    pathTargets = new[] { objectName };
                    afterDot = false;
                }
                else if (nextIsDot && TryGlobalObject(identifier, out var globalName))
                {
                    output.Append(globalName);
                    pathObject = globalName;
                    pathTargets = new[] { globalName };
                    afterDot = false;
                }
                else if (afterDot && string.Equals(pathObject, "$User", StringComparison.Ordinal))
                {
                    output.Append(CanonicalUserField(identifier));
                    pathObject = objectName;
                    pathTargets = new[] { objectName };
                    afterDot = false;
                }
                else if (afterDot && string.Equals(pathObject, "$Label", StringComparison.Ordinal))
                {
                    if (nextIsDot && IsLabelNamespace(identifier))
                    {
                        pathObject = "$Label";
                        pathTargets = new[] { "$Label" };
                        while (index < formula.Length && char.IsWhiteSpace(formula[index]))
                        {
                            index++;
                        }

                        if (index < formula.Length && formula[index] == '.')
                        {
                            index++;
                        }

                        afterDot = true;
                        continue;
                    }

                    output.Append(CanonicalLabelName(identifier));
                    pathObject = objectName;
                    pathTargets = new[] { objectName };
                    afterDot = false;
                }
                else if (afterDot && string.Equals(pathObject, "$Setup", StringComparison.Ordinal))
                {
                    var settingName = CanonicalSetupObject(identifier);
                    output.Append(settingName);
                    pathObject = settingName;
                    pathTargets = new[] { settingName };
                    afterDot = false;
                }
                else if (afterDot && IsSyntheticGlobal(pathObject))
                {
                    output.Append(CanonicalSyntheticGlobalField(pathObject, identifier));
                    pathObject = objectName;
                    pathTargets = new[] { objectName };
                    afterDot = false;
                }
                else if (afterDot && TryGlobalSObject(pathObject, out _))
                {
                    output.Append(CanonicalGlobalField(pathObject, identifier));
                    pathObject = objectName;
                    pathTargets = new[] { objectName };
                    afterDot = false;
                }
                else if (nextIsDot && TryRelationshipOnAny(afterDot ? pathTargets : new[] { objectName }, identifier, out var relationshipName, out var nextTargets))
                {
                    output.Append(relationshipName);
                    pathTargets = nextTargets;
                    pathObject = nextTargets[0];
                    afterDot = false;
                }
                else if (nextIsDot && TryTypeQualifier(afterDot ? pathTargets : new[] { objectName }, identifier, out var typeName, out var typeTargets))
                {
                    output.Append(typeName);
                    pathTargets = typeTargets;
                    pathObject = typeName;
                    afterDot = false;
                }
                else if (TryFieldNameOnAny(afterDot ? pathTargets : new[] { pathObject }, identifier, out var canonicalField))
                {
                    output.Append(canonicalField);
                    pathObject = objectName;
                    pathTargets = new[] { objectName };
                    afterDot = false;
                }
                else if (!afterDot && TryFieldName(objectName, identifier, out var rootField))
                {
                    output.Append(rootField);
                    pathObject = objectName;
                    pathTargets = new[] { objectName };
                    afterDot = false;
                }
                else
                {
                    output.Append(identifier);
                    pathObject = objectName;
                    pathTargets = new[] { objectName };
                    afterDot = false;
                }

                continue;
            }

            if (current == '.')
            {
                afterDot = true;
            }
            else if (!char.IsWhiteSpace(current))
            {
                pathObject = objectName;
                pathTargets = new[] { objectName };
                afterDot = false;
            }

            output.Append(current);
            index++;
        }

        return output.ToString();
    }

    private static List<string> FieldPaths(string formula)
    {
        var paths = new List<string>();
        if (string.IsNullOrEmpty(formula))
        {
            return paths;
        }

        var index = 0;
        while (index < formula.Length)
        {
            var current = formula[index];
            if (current == '"' || current == '\'')
            {
                index++;
                while (index < formula.Length)
                {
                    if (formula[index] == '\\' && index + 1 < formula.Length)
                    {
                        index += 2;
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
                index += 2;
                while (index < formula.Length)
                {
                    if (formula[index] == '*' && index + 1 < formula.Length && formula[index + 1] == '/')
                    {
                        index += 2;
                        break;
                    }

                    index++;
                }

                continue;
            }

            if (!IsFormulaIdentifierStart(current))
            {
                index++;
                continue;
            }

            var start = index;
            index++;
            while (index < formula.Length && IsFormulaIdentifierPart(formula[index]))
            {
                index++;
            }

            var path = formula.Substring(start, index - start);
            var lookahead = index;
            while (lookahead < formula.Length && char.IsWhiteSpace(formula[lookahead]))
            {
                lookahead++;
            }

            if (lookahead < formula.Length && formula[lookahead] == '(')
            {
                continue;
            }

            while (lookahead < formula.Length && formula[lookahead] == '.')
            {
                lookahead++;
                while (lookahead < formula.Length && char.IsWhiteSpace(formula[lookahead]))
                {
                    lookahead++;
                }

                if (lookahead >= formula.Length || !IsFormulaIdentifierStart(formula[lookahead]))
                {
                    break;
                }

                var partStart = lookahead;
                lookahead++;
                while (lookahead < formula.Length && IsFormulaIdentifierPart(formula[lookahead]))
                {
                    lookahead++;
                }

                path += "." + formula.Substring(partStart, lookahead - partStart);
                index = lookahead;
                while (lookahead < formula.Length && char.IsWhiteSpace(formula[lookahead]))
                {
                    lookahead++;
                }
            }

            if (path.Contains('.'))
            {
                paths.Add(path);
            }
        }

        return paths;
    }

    private static DescribeFieldResult FieldDescribe(string objectName, string fieldName)
    {
        if (string.IsNullOrWhiteSpace(objectName) || string.IsNullOrWhiteSpace(fieldName))
        {
            return null;
        }

        var fields = SchemaCatalog.GetType(objectName)?.getDescribe()?.fields?.getMap();
        if (fields == null)
        {
            return null;
        }

        var direct = fields.get(fieldName)?.getDescribe();
        if (direct != null)
        {
            return direct;
        }

        foreach (var name in fields.keySet())
        {
            if (string.Equals(name, fieldName, StringComparison.OrdinalIgnoreCase))
            {
                return fields.get(name)?.getDescribe();
            }
        }

        return null;
    }

    private static bool IsGlobalPath(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || path[0] != '$')
        {
            return false;
        }

        var separator = path.IndexOf('.');
        var root = separator < 0 ? path : path.Substring(0, separator);
        return TryGlobalObject(root, out _);
    }

    private static bool TryGlobalObject(string identifier, out string canonical)
    {
        canonical = null;
        if (string.Equals(identifier, "$User", StringComparison.OrdinalIgnoreCase))
        {
            canonical = "$User";
            return true;
        }

        if (string.Equals(identifier, "$Label", StringComparison.OrdinalIgnoreCase))
        {
            canonical = "$Label";
            return true;
        }

        if (string.Equals(identifier, "$Organization", StringComparison.OrdinalIgnoreCase))
        {
            canonical = "$Organization";
            return true;
        }

        if (string.Equals(identifier, "$Profile", StringComparison.OrdinalIgnoreCase))
        {
            canonical = "$Profile";
            return true;
        }

        if (string.Equals(identifier, "$UserRole", StringComparison.OrdinalIgnoreCase))
        {
            canonical = "$UserRole";
            return true;
        }

        if (string.Equals(identifier, "$Setup", StringComparison.OrdinalIgnoreCase))
        {
            canonical = "$Setup";
            return true;
        }

        if (string.Equals(identifier, "$Api", StringComparison.OrdinalIgnoreCase))
        {
            canonical = "$Api";
            return true;
        }

        if (string.Equals(identifier, "$System", StringComparison.OrdinalIgnoreCase))
        {
            canonical = "$System";
            return true;
        }

        if (string.Equals(identifier, "$Permission", StringComparison.OrdinalIgnoreCase))
        {
            canonical = "$Permission";
            return true;
        }

        return false;
    }

    private static bool IsSyntheticGlobal(string globalName) =>
        string.Equals(globalName, "$Api", StringComparison.Ordinal)
        || string.Equals(globalName, "$System", StringComparison.Ordinal)
        || string.Equals(globalName, "$Permission", StringComparison.Ordinal);

    private static string CanonicalSyntheticGlobalField(string globalName, string identifier)
    {
        if (string.Equals(globalName, "$Api", StringComparison.Ordinal))
        {
            return CanonicalApiField(identifier);
        }

        if (string.Equals(globalName, "$System", StringComparison.Ordinal)
            && string.Equals(identifier, "OriginDateTime", StringComparison.OrdinalIgnoreCase))
        {
            return "OriginDateTime";
        }

        return identifier;
    }

    private static string CanonicalApiField(string identifier)
    {
        if (string.Equals(identifier, "Session_ID", StringComparison.OrdinalIgnoreCase))
        {
            return "Session_ID";
        }

        if (TryApiServerUrl(identifier, out var kind, out var versionCode))
        {
            return kind + "_" + versionCode;
        }

        return identifier;
    }

    // Salesforce encodes the SOAP API version in the merge-field suffix:
    // $Api.Enterprise_Server_URL_140 is version 14.0 and $Api.Partner_Server_URL_90 is version 9.0.
    private static bool TryApiServerUrl(string identifier, out string kind, out string versionCode)
    {
        kind = null;
        versionCode = null;
        if (string.IsNullOrWhiteSpace(identifier))
        {
            return false;
        }

        const string enterprise = "Enterprise_Server_URL_";
        const string partner = "Partner_Server_URL_";
        string prefix = null;
        if (identifier.StartsWith(enterprise, StringComparison.OrdinalIgnoreCase))
        {
            prefix = enterprise;
            kind = "Enterprise_Server_URL";
        }
        else if (identifier.StartsWith(partner, StringComparison.OrdinalIgnoreCase))
        {
            prefix = partner;
            kind = "Partner_Server_URL";
        }

        if (prefix == null)
        {
            return false;
        }

        versionCode = identifier.Substring(prefix.Length);
        if (versionCode.Length == 0)
        {
            return false;
        }

        foreach (var character in versionCode)
        {
            if (!char.IsDigit(character))
            {
                kind = null;
                versionCode = null;
                return false;
            }
        }

        return true;
    }

    private static DisplayType SyntheticGlobalDisplayType(string globalName, string fieldName)
    {
        if (string.Equals(globalName, "$System", StringComparison.Ordinal)
            && string.Equals(fieldName, "OriginDateTime", StringComparison.Ordinal))
        {
            return DisplayType.DATETIME;
        }

        if (string.Equals(globalName, "$Permission", StringComparison.Ordinal))
        {
            return DisplayType.BOOLEAN;
        }

        return DisplayType.STRING;
    }

    private static object SyntheticGlobalValue(string globalName, string fieldName)
    {
        if (string.Equals(globalName, "$System", StringComparison.Ordinal)
            && string.Equals(fieldName, "OriginDateTime", StringComparison.Ordinal))
        {
            return Datetime.newInstanceGmt(1900, 1, 1, 0, 0, 0);
        }

        if (string.Equals(globalName, "$Api", StringComparison.Ordinal))
        {
            return CurrentApiValue(fieldName);
        }

        if (string.Equals(globalName, "$Permission", StringComparison.Ordinal))
        {
            return CustomPermissionRuntime.Has(fieldName);
        }

        return null;
    }

    private static object CurrentApiValue(string fieldName)
    {
        if (string.Equals(fieldName, "Session_ID", StringComparison.OrdinalIgnoreCase))
        {
            return UserInfo.getSessionId();
        }

        if (!TryApiServerUrl(fieldName, out var kind, out var versionCode)
            || !TryApiVersion(versionCode, out var version))
        {
            return null;
        }

        var soapKind = string.Equals(kind, "Enterprise_Server_URL", StringComparison.Ordinal) ? "c" : "u";
        var organizationId = UserInfo.getOrganizationId()?.ToString() ?? "00D000000000001";
        return "https://local.moxygen.sharp/services/Soap/" + soapKind + "/" + version + "/" + organizationId;
    }

    private static bool TryApiVersion(string versionCode, out string version)
    {
        version = null;
        if (!int.TryParse(versionCode, NumberStyles.None, CultureInfo.InvariantCulture, out var encoded) || encoded <= 0)
        {
            return false;
        }

        version = (encoded / 10).ToString(CultureInfo.InvariantCulture) + "." + (encoded % 10).ToString(CultureInfo.InvariantCulture);
        return true;
    }

    private static bool TryGlobalSObject(string globalName, out string objectName)
    {
        objectName = null;
        if (string.Equals(globalName, "$Organization", StringComparison.OrdinalIgnoreCase))
        {
            objectName = "Organization";
            return true;
        }

        if (string.Equals(globalName, "$Profile", StringComparison.OrdinalIgnoreCase))
        {
            objectName = "Profile";
            return true;
        }

        if (string.Equals(globalName, "$UserRole", StringComparison.OrdinalIgnoreCase))
        {
            objectName = "UserRole";
            return true;
        }

        return false;
    }

    private static string CanonicalGlobalField(string globalName, string identifier)
    {
        if (!TryGlobalSObject(globalName, out var objectName))
        {
            return identifier;
        }

        var describe = FieldDescribe(objectName, identifier);
        return describe?.getName() ?? identifier;
    }

    private static string CanonicalUserField(string identifier)
    {
        var describe = UserFieldDescribe(identifier);
        if (describe?.getName() != null)
        {
            return describe.getName();
        }

        if (string.Equals(identifier, "UserType", StringComparison.OrdinalIgnoreCase))
        {
            return "UserType";
        }

        if (string.Equals(identifier, "UITheme", StringComparison.OrdinalIgnoreCase))
        {
            return "UITheme";
        }

        if (string.Equals(identifier, "UIThemeDisplayed", StringComparison.OrdinalIgnoreCase))
        {
            return "UIThemeDisplayed";
        }

        return identifier;
    }

    private static DescribeFieldResult UserFieldDescribe(string fieldName) => FieldDescribe("User", fieldName);

    private static string CanonicalLabelName(string identifier) =>
        TryFindLabel(identifier, out var canonical, out _) ? canonical : identifier;

    // Unpackaged orgs address custom labels as $Label.c.labelName. This runtime
    // has no managed namespace, so c is the only namespace that resolves.
    private static bool IsLabelNamespace(string identifier) =>
        string.Equals(identifier, "c", StringComparison.OrdinalIgnoreCase);

    private static object CurrentUserValue(string fieldName)
    {
        if (string.Equals(fieldName, "Id", StringComparison.OrdinalIgnoreCase))
        {
            return UserInfo.getUserId();
        }

        if (string.Equals(fieldName, "FirstName", StringComparison.OrdinalIgnoreCase))
        {
            return UserInfo.getFirstName();
        }

        if (string.Equals(fieldName, "LastName", StringComparison.OrdinalIgnoreCase))
        {
            return UserInfo.getLastName();
        }

        if (string.Equals(fieldName, "Name", StringComparison.OrdinalIgnoreCase))
        {
            return UserInfo.getName();
        }

        if (string.Equals(fieldName, "Username", StringComparison.OrdinalIgnoreCase))
        {
            return UserInfo.getUserName();
        }

        if (string.Equals(fieldName, "Email", StringComparison.OrdinalIgnoreCase))
        {
            return UserInfo.getUserEmail();
        }

        if (string.Equals(fieldName, "ProfileId", StringComparison.OrdinalIgnoreCase))
        {
            return UserInfo.getProfileId();
        }

        if (string.Equals(fieldName, "UserRoleId", StringComparison.OrdinalIgnoreCase))
        {
            return UserInfo.getUserRoleId();
        }

        if (string.Equals(fieldName, "LocaleSidKey", StringComparison.OrdinalIgnoreCase))
        {
            return UserInfo.getLocale();
        }

        if (string.Equals(fieldName, "LanguageLocaleKey", StringComparison.OrdinalIgnoreCase))
        {
            return UserInfo.getLanguage();
        }

        if (string.Equals(fieldName, "TimeZoneSidKey", StringComparison.OrdinalIgnoreCase))
        {
            return UserInfo.getTimeZone()?.getID();
        }

        if (string.Equals(fieldName, "Type", StringComparison.OrdinalIgnoreCase)
            || string.Equals(fieldName, "UserType", StringComparison.OrdinalIgnoreCase))
        {
            return UserInfo.getUserType();
        }

        if (string.Equals(fieldName, "UITheme", StringComparison.OrdinalIgnoreCase))
        {
            return UserInfo.getUiTheme();
        }

        if (string.Equals(fieldName, "UIThemeDisplayed", StringComparison.OrdinalIgnoreCase))
        {
            return UserInfo.getUiThemeDisplayed();
        }

        if (string.Equals(fieldName, "IsActive", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return null;
    }

    private static object CurrentLabelValue(string labelName) =>
        TryFindLabel(labelName, out _, out var value) ? value : null;

    private static SObject LoadGlobalRecord(string globalName)
    {
        if (string.Equals(globalName, "$Organization", StringComparison.Ordinal))
        {
            var organizationId = UserInfo.getOrganizationId();
            var stored = SafeGetById(organizationId);
            if (stored != null)
            {
                return stored;
            }

            QueryGlobalRecord("SELECT Id FROM Organization LIMIT 1");
            return SafeGetById(organizationId);
        }

        if (string.Equals(globalName, "$Profile", StringComparison.Ordinal))
        {
            var profileId = UserInfo.getProfileId();
            var stored = SafeGetById(profileId);
            if (stored != null)
            {
                return stored;
            }

            QueryGlobalRecord("SELECT Id FROM Profile LIMIT 1");
            return SafeGetById(profileId);
        }

        if (string.Equals(globalName, "$UserRole", StringComparison.Ordinal))
        {
            var roleId = UserInfo.getUserRoleId();
            if (roleId == null)
            {
                return null;
            }

            return SafeGetById(roleId) ?? QueryGlobalRecord("SELECT Id FROM UserRole WHERE Id = '" + roleId + "'");
        }

        return null;
    }

    private static SObject SafeGetById(ID id)
    {
        if (id == null)
        {
            return null;
        }

        try
        {
            return LocalDatabase.GetById(id);
        }
        catch (global::System.Exception)
        {
            return null;
        }
    }

    private static SObject QueryGlobalRecord(string query)
    {
        if (LocalDatabase.QueryHandler == null)
        {
            return null;
        }

        try
        {
            var rows = LocalDatabase.QueryHandler(query, new Map<string, object>());
            return rows == null || rows.Count == 0 ? null : rows[0];
        }
        catch (global::System.Exception)
        {
            return null;
        }
    }

    private static object FallbackGlobalValue(string globalName, string fieldName)
    {
        if (string.Equals(globalName, "$Organization", StringComparison.Ordinal))
        {
            if (string.Equals(fieldName, "Id", StringComparison.OrdinalIgnoreCase))
            {
                return UserInfo.getOrganizationId();
            }

            if (string.Equals(fieldName, "Name", StringComparison.OrdinalIgnoreCase))
            {
                return UserInfo.getOrganizationName();
            }
        }

        if (string.Equals(globalName, "$Profile", StringComparison.Ordinal)
            && string.Equals(fieldName, "Id", StringComparison.OrdinalIgnoreCase))
        {
            return UserInfo.getProfileId();
        }

        if (string.Equals(globalName, "$UserRole", StringComparison.Ordinal)
            && string.Equals(fieldName, "Id", StringComparison.OrdinalIgnoreCase))
        {
            return UserInfo.getUserRoleId();
        }

        return null;
    }

    // Compile keeps TODAY()/NOW()/TIMENOW() as sformula functions. Evaluation rewrites
    // them to DATEVALUE/DATETIMEVALUE/TIMEVALUE literals from the same runtime clock
    // Date.today() and Datetime.now() already use, so a cached formula definition
    // cannot freeze the host JavaScript clock. TIMENOW() is the current GMT time.
    private static string ApplyRuntimeClock(string formula)
    {
        if (string.IsNullOrEmpty(formula))
        {
            return formula;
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

                if (lookahead < formula.Length && formula[lookahead] == '('
                    && (string.Equals(identifier, "TODAY", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(identifier, "NOW", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(identifier, "TIMENOW", StringComparison.OrdinalIgnoreCase)))
                {
                    lookahead++;
                    while (lookahead < formula.Length && char.IsWhiteSpace(formula[lookahead]))
                    {
                        lookahead++;
                    }

                    if (lookahead < formula.Length && formula[lookahead] == ')')
                    {
                        output.Append(RuntimeClockLiteral(identifier));
                        index = lookahead + 1;
                        continue;
                    }
                }

                output.Append(identifier);
                continue;
            }

            output.Append(current);
            index++;
        }

        return output.ToString();
    }

    private static string RuntimeClockLiteral(string identifier)
    {
        if (string.Equals(identifier, "TODAY", StringComparison.OrdinalIgnoreCase))
        {
            return "DATEVALUE(\"" + Date.today().format() + "\")";
        }

        return identifier.ToUpperInvariant() + "()";
    }

    private static void AddSetupPathTypes(Dictionary<string, object> globalType, string[] parts)
    {
        if (globalType == null || parts == null || parts.Length < 3)
        {
            return;
        }

        var properties = globalType["properties"] as Dictionary<string, object>;
        if (properties == null)
        {
            return;
        }

        var settingName = CanonicalSetupObject(parts[1]);
        if (!properties.TryGetValue(settingName, out var existing) || existing is not Dictionary<string, object> settingType)
        {
            settingType = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["type"] = "object",
                ["sobject"] = settingName,
                ["properties"] = FieldTypes(settingName)
            };
            properties[settingName] = settingType;
        }

        var settingProperties = settingType["properties"] as Dictionary<string, object>;
        if (settingProperties == null)
        {
            return;
        }

        var fieldName = CanonicalSetupField(settingName, parts[parts.Length - 1]);
        if (!settingProperties.ContainsKey(fieldName))
        {
            var describe = FieldDescribe(settingName, fieldName);
            settingProperties[fieldName] = describe == null
                ? new Dictionary<string, object> { ["type"] = "string" }
                : FieldType(describe);
        }
    }

    private static void AddSetupContext(Dictionary<string, object> setup, string[] parts)
    {
        if (setup == null || parts == null || parts.Length < 3)
        {
            return;
        }

        var settingName = CanonicalSetupObject(parts[1]);
        if (setup.TryGetValue(settingName, out var existing) && existing == null)
        {
            return;
        }

        if (existing is not Dictionary<string, object> nested)
        {
            nested = new Dictionary<string, object>(StringComparer.Ordinal);
            setup[settingName] = nested;
        }

        var fieldName = CanonicalSetupField(settingName, parts[parts.Length - 1]);
        var record = LoadSetupRecord(settingName);
        if (record == null)
        {
            nested[fieldName] = null;
            return;
        }

        var describe = FieldDescribe(settingName, fieldName);
        var raw = describe?.isCalculated() == true
            ? FormulaRuntime.Read(record, describe.getName())
            : record.GetStoredField(describe?.getName() ?? fieldName) ?? record.Peek(fieldName);
        nested[fieldName] = ContextValue(raw, describe?.getType() ?? DisplayType.STRING);
    }

    private static string CanonicalSetupObject(string identifier)
    {
        var describe = SchemaCatalog.GetType(identifier)?.getDescribe();
        return describe?.getName() ?? identifier;
    }

    private static string CanonicalSetupField(string settingName, string identifier)
    {
        var describe = FieldDescribe(settingName, identifier);
        return describe?.getName() ?? identifier;
    }

    // $Setup reads hierarchy custom settings only. Salesforce documents $Setup
    // as a hierarchy custom setting merge field, and formula fields cannot use
    // list custom settings. Ordinary custom objects are ignored even when a
    // stored row exists. Hierarchy rows still merge user, profile, then org
    // when SetupOwnerId or Name identifies them. A single unlabeled org row,
    // which is how coverage currently stores CoverageSetting__c, is used as-is.
    private static SObject LoadSetupRecord(string settingName)
    {
        if (string.IsNullOrWhiteSpace(settingName) || SchemaCatalog.GetType(settingName) == null)
        {
            return null;
        }

        if (!SchemaCatalog.IsHierarchyCustomSetting(settingName))
        {
            return null;
        }

        var rows = QueryGlobalRecords("SELECT " + SetupFieldList(settingName) + " FROM " + settingName);
        if (rows.Count == 0)
        {
            return null;
        }

        var userId = IdText(UserInfo.getUserId());
        var profileId = IdText(UserInfo.getProfileId());
        var organizationId = IdText(UserInfo.getOrganizationId());
        SObject userRow = null;
        SObject profileRow = null;
        SObject organizationRow = null;
        foreach (var row in rows)
        {
            var owner = SetupOwnerText(row);
            var name = Convert.ToString(row.GetStoredField("Name") ?? row.Peek("Name"), CultureInfo.InvariantCulture);
            if (MatchesSetupOwner(owner, userId) || MatchesSetupOwner(name, userId))
            {
                userRow = row;
            }
            else if (MatchesSetupOwner(owner, profileId) || MatchesSetupOwner(name, profileId))
            {
                profileRow = row;
            }
            else if (MatchesSetupOwner(owner, organizationId) || MatchesSetupOwner(name, organizationId) || string.Equals(name, "Org", StringComparison.OrdinalIgnoreCase) || (string.IsNullOrWhiteSpace(owner) && !CustomSettingRuntime.LooksLikeId(name)))
            {
                organizationRow = row;
            }
        }

        if (userRow == null && profileRow == null && organizationRow == null)
        {
            return rows[0];
        }

        return MergeSetupRows(settingName, organizationRow, profileRow, userRow);
    }

    private static SObject MergeSetupRows(string settingName, SObject organizationRow, SObject profileRow, SObject userRow)
    {
        var merged = SchemaCatalog.NewSObject(settingName);
        OverlaySetupRow(merged, organizationRow);
        OverlaySetupRow(merged, profileRow);
        OverlaySetupRow(merged, userRow);
        return merged;
    }

    private static void OverlaySetupRow(SObject target, SObject source)
    {
        if (target == null || source == null)
        {
            return;
        }

        foreach (var field in source.getPopulatedFieldsAsMap())
        {
            if (field.Value == null)
            {
                continue;
            }

            target.put(field.Key, field.Value);
        }
    }

    private static string SetupOwnerText(SObject row)
    {
        if (row == null)
        {
            return null;
        }

        var owner = row.GetStoredField("SetupOwnerId") ?? row.Peek("SetupOwnerId");
        return IdText(owner);
    }

    private static string IdText(object value)
    {
        if (value is ID id)
        {
            return id.ToString();
        }

        var text = Convert.ToString(value, CultureInfo.InvariantCulture);
        return string.IsNullOrWhiteSpace(text) ? null : text;
    }

    private static bool MatchesSetupOwner(string value, string expected)
    {
        if (string.IsNullOrWhiteSpace(value) || string.IsNullOrWhiteSpace(expected))
        {
            return false;
        }

        if (string.Equals(value, expected, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return value.Length >= 15 && expected.Length >= 15
            && string.Equals(value.Substring(0, 15), expected.Substring(0, 15), StringComparison.OrdinalIgnoreCase);
    }

    private static string SetupFieldList(string settingName)
    {
        var names = new List<string>();
        var fields = SchemaCatalog.GetType(settingName)?.getDescribe()?.fields?.getMap();
        if (fields != null)
        {
            foreach (var name in fields.keySet())
            {
                var describe = fields.get(name)?.getDescribe();
                if (describe?.getName() != null && !names.Contains(describe.getName()))
                {
                    names.Add(describe.getName());
                }
            }
        }

        if (!names.Contains("Id"))
        {
            names.Insert(0, "Id");
        }

        if (!names.Contains("Name"))
        {
            names.Add("Name");
        }

        return names.Count == 0 ? "Id, Name" : string.Join(", ", names);
    }

    private static List<SObject> QueryGlobalRecords(string query)
    {
        if (LocalDatabase.QueryHandler == null)
        {
            return new List<SObject>();
        }

        try
        {
            return LocalDatabase.QueryHandler(query, new Map<string, object>()) ?? new List<SObject>();
        }
        catch (global::System.Exception)
        {
            return new List<SObject>();
        }
    }

    private static bool TryFindLabel(string identifier, out string canonical, out string value)
    {
        canonical = null;
        value = null;
        if (string.IsNullOrWhiteSpace(identifier))
        {
            return false;
        }

        foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            global::System.Type labelType;
            try
            {
                labelType = assembly.GetType("Apex.System.Label");
            }
            catch (Exception)
            {
                continue;
            }

            if (labelType == null)
            {
                continue;
            }

            foreach (var property in labelType.GetProperties(BindingFlags.Public | BindingFlags.Static))
            {
                if (property.PropertyType != typeof(string) || !string.Equals(property.Name, identifier, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                canonical = property.Name;
                value = property.GetValue(null) as string;
                return true;
            }
        }

        return false;
    }

    private static bool TryFieldName(string objectName, string identifier, out string canonical)
    {
        canonical = null;
        var describe = FieldDescribe(objectName, identifier);
        if (describe?.getName() == null)
        {
            return false;
        }

        canonical = describe.getName();
        return true;
    }

    private static bool TryFieldNameOnAny(string[] objectNames, string identifier, out string canonical)
    {
        canonical = null;
        foreach (var objectName in objectNames ?? Array.Empty<string>())
        {
            if (TryFieldName(objectName, identifier, out canonical))
            {
                return true;
            }
        }

        return false;
    }

    private static DescribeFieldResult FieldDescribeOnAny(string[] objectNames, string fieldName)
    {
        foreach (var objectName in objectNames ?? Array.Empty<string>())
        {
            var describe = FieldDescribe(objectName, fieldName);
            if (describe != null)
            {
                return describe;
            }
        }

        return null;
    }

    private static bool TryRelationship(string objectName, string identifier, out string relationshipName, out string[] targetObjects)
    {
        relationshipName = null;
        targetObjects = Array.Empty<string>();
        var fields = SchemaCatalog.GetType(objectName)?.getDescribe()?.fields?.getMap();
        if (fields == null || string.IsNullOrWhiteSpace(identifier))
        {
            return false;
        }

        foreach (var name in fields.keySet())
        {
            var describe = fields.get(name)?.getDescribe();
            if (describe == null || string.IsNullOrWhiteSpace(describe.getRelationshipName()))
            {
                continue;
            }

            if (!string.Equals(describe.getRelationshipName(), identifier, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var targets = describe.getReferenceTo();
            if (targets == null || targets.size() == 0)
            {
                return false;
            }

            var names = new List<string>();
            for (var index = 0; index < targets.size(); index++)
            {
                var target = targets.get(index)?.ToString();
                if (!string.IsNullOrWhiteSpace(target) && names.All(existing => !string.Equals(existing, target, StringComparison.OrdinalIgnoreCase)))
                {
                    names.Add(target);
                }
            }

            if (names.Count == 0)
            {
                return false;
            }

            relationshipName = describe.getRelationshipName();
            targetObjects = names.ToArray();
            return true;
        }

        return false;
    }

    private static bool TryRelationshipOnAny(string[] objectNames, string identifier, out string relationshipName, out string[] targetObjects)
    {
        relationshipName = null;
        targetObjects = Array.Empty<string>();
        foreach (var objectName in objectNames ?? Array.Empty<string>())
        {
            if (TryRelationship(objectName, identifier, out relationshipName, out targetObjects))
            {
                return true;
            }
        }

        return false;
    }

    private static string CanonicalRelationshipName(string objectName, string identifier) =>
        TryRelationship(objectName, identifier, out var relationshipName, out _) ? relationshipName : identifier;

    // Polymorphic formula paths can name a lookup target after the relationship,
    // for example What.Account.Name or Who.Contact.Email.
    private static bool TryTypeQualifier(string[] objectNames, string identifier, out string canonicalName, out string[] targetObjects)
    {
        canonicalName = null;
        targetObjects = Array.Empty<string>();
        if (string.IsNullOrWhiteSpace(identifier) || objectNames == null || objectNames.Length == 0)
        {
            return false;
        }

        foreach (var objectName in objectNames)
        {
            if (!string.Equals(objectName, identifier, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            canonicalName = CanonicalTypeName(objectName) ?? objectName;
            targetObjects = new[] { canonicalName };
            return true;
        }

        return false;
    }

    private static bool TryBindTypeQualifier(SObject record, string identifier, out string canonicalName)
    {
        canonicalName = null;
        if (record == null || string.IsNullOrWhiteSpace(identifier) || !string.Equals(record.ApiName, identifier, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        canonicalName = CanonicalTypeName(record.ApiName) ?? record.ApiName;
        return true;
    }

    private static string CanonicalTypeName(string identifier)
    {
        if (string.IsNullOrWhiteSpace(identifier) || !SchemaCatalog.IsRegistered(identifier))
        {
            return null;
        }

        return SchemaCatalog.GetType(identifier)?.getDescribe()?.getName();
    }

    // Custom lookup values can be stored as strings after SOQL. Resolve those
    // ids here so formula reads can load the parent without changing SObject.
    // Polymorphic lookups such as Task.WhatId load whichever target type the id identifies.
    private static SObject LoadRelated(SObject record, string relationshipName)
    {
        if (record == null || string.IsNullOrWhiteSpace(relationshipName))
        {
            return null;
        }

        var lookupField = LookupFieldName(record.ApiName, relationshipName);
        var raw = record.GetStoredField(lookupField) ?? record.Peek(lookupField);
        ID relatedId = raw as ID;
        if (relatedId == null && raw is string text && text.Length is 15 or 18)
        {
            relatedId = ID.valueOf(text);
        }

        // Prefer the stored related row. SOQL parent projections can omit
        // fields such as Account.BillingCity even when Account.Name was selected.
        var related = relatedId == null ? null : LocalDatabase.GetById(relatedId);
        related ??= record.getSObject(relationshipName);
        if (related != null && related.Id != null)
        {
            related = LocalDatabase.GetById(related.Id) ?? related;
        }

        return related != null && LookupAllows(record.ApiName, relationshipName, related.ApiName) ? related : null;
    }

    private static bool LookupAllows(string objectName, string relationshipName, string relatedApiName)
    {
        if (string.IsNullOrWhiteSpace(relatedApiName))
        {
            return false;
        }

        if (!TryRelationship(objectName, relationshipName, out _, out var targets) || targets.Length == 0)
        {
            return true;
        }

        return targets.Any(target => string.Equals(target, relatedApiName, StringComparison.OrdinalIgnoreCase));
    }

    private static string LookupFieldName(string objectName, string relationshipName)
    {
        var fields = SchemaCatalog.GetType(objectName)?.getDescribe()?.fields?.getMap();
        if (fields != null && !string.IsNullOrWhiteSpace(relationshipName))
        {
            foreach (var name in fields.keySet())
            {
                var describe = fields.get(name)?.getDescribe();
                if (describe != null && string.Equals(describe.getRelationshipName(), relationshipName, StringComparison.OrdinalIgnoreCase))
                {
                    return describe.getName();
                }
            }
        }

        if (!string.IsNullOrWhiteSpace(relationshipName) && relationshipName.EndsWith("__r", StringComparison.OrdinalIgnoreCase))
        {
            return relationshipName.Substring(0, relationshipName.Length - 3) + "__c";
        }

        return string.IsNullOrWhiteSpace(relationshipName) ? relationshipName : relationshipName + "Id";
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
            DisplayType.TIME => AsTime(value),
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
            if (definition.IsField) number = Wide9CCompat.FormulaScale(number, definition.Scale);
        }
        else number = WholeNumber(number, definition);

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

    private static object AsTime(object value)
    {
        if (value is Time already)
        {
            return already;
        }

        var text = Convert.ToString(value, CultureInfo.InvariantCulture);
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        var trimmed = text.Trim().TrimEnd('Z');
        var parts = trimmed.Split(':', '.');
        if (parts.Length < 2
            || !int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var hour)
            || !int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var minute))
        {
            return null;
        }

        var second = parts.Length > 2 && int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsedSecond) ? parsedSecond : 0;
        var millisecond = parts.Length > 3 && int.TryParse(parts[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsedMs) ? parsedMs : 0;
        return Time.newInstance(hour, minute, second, millisecond);
    }
}

internal static partial class SformulaHost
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
        return TryCompilePayload(payload, out fields);
    }

    public static bool TryCompileValidation(string formula, Dictionary<string, object> inputTypes, out string[] fields) =>
        TryCompilePayload(JsonSerializer.Serialize(new Dictionary<string, object>
        {
            ["formula"] = formula,
            ["inputTypes"] = inputTypes,
            ["blankAsZero"] = true,
            ["returnType"] = "boolean",
            ["validation"] = true
        }), out fields);

    private static bool TryCompilePayload(string payload, out string[] fields)
    {
        fields = Array.Empty<string>();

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

    private static readonly Dictionary<string, int> CompiledIds = new(StringComparer.Ordinal);
    private const int MaxCompiled = 512;

    private static readonly Dictionary<string, (bool Ok, object Value)> Results = new(StringComparer.Ordinal);
    private const int MaxResults = 20000;

    public static bool TryEvaluate(object request, out object value)
    {
        value = null;
        lock (Gate)
        {
            var payload = EvaluationPayload(request, out var resultKey);
            payload = WithClock(request, payload, ref resultKey);
            payload = WithZone(request, payload, ref resultKey);
            if (resultKey != null && Results.TryGetValue(resultKey, out var cached))
            {
                value = cached.Value;
                return cached.Ok;
            }

            if (!TryInvoke("moxygenEvaluate", payload, out var document))
            {
                CompiledIds.Clear();
                Results.Clear();
                return false;
            }

            using (document)
            {
                var ok = document.RootElement.GetProperty("ok").GetBoolean();
                if (!ok && Strict && document.RootElement.TryGetProperty("error", out var why) && why.GetString() == "moxygen-division-by-zero") { DividedByZero = true; return false; }
                if (ok)
                {
                    value = ReadJson(document.RootElement.GetProperty("value"));
                }

                if (resultKey != null)
                {
                    if (Results.Count >= MaxResults)
                    {
                        Results.Clear();
                    }

                    Results[resultKey] = (ok, value);
                }

                return ok;
            }
        }
    }

    // Parsing a formula in Jint costs far more than evaluating it, so compiled
    // formulas stay in the engine and later evaluations send only their id.
    // Clock functions are already literals here, so equal inputs give equal results.
    private static string EvaluationPayload(object request, out string resultKey)
    {
        resultKey = null;
        if (request is not Dictionary<string, object> fields)
        {
            return JsonSerializer.Serialize(request);
        }

        var compile = new Dictionary<string, object>();
        if (Strict && !fields.ContainsKey("strict") && fields.TryGetValue("formula", out var text) && text is string ft && (ft.Contains('/') || ft.Contains("MOD", StringComparison.OrdinalIgnoreCase))) compile["strict"] = true;
        foreach (var field in fields)
        {
            if (field.Key != "context")
            {
                compile[field.Key] = field.Value;
            }
        }

        var compileKey = JsonSerializer.Serialize(compile);
        fields.TryGetValue("context", out var context);
        if (CompiledIds.TryGetValue(compileKey, out var id))
        {
            resultKey = JsonSerializer.Serialize(compile.ContainsKey("strict") ? new Dictionary<string, object> { ["id"] = id, ["strict"] = compile["strict"], ["context"] = context } : new Dictionary<string, object> { ["id"] = id, ["context"] = context });
            return resultKey;
        }

        var clear = CompiledIds.Count >= MaxCompiled;
        if (clear)
        {
            CompiledIds.Clear();
            Results.Clear();
        }

        id = CompiledIds.Count + 1;
        CompiledIds[compileKey] = id;
        resultKey = JsonSerializer.Serialize(compile.ContainsKey("strict") ? new Dictionary<string, object> { ["id"] = id, ["strict"] = compile["strict"], ["context"] = context } : new Dictionary<string, object> { ["id"] = id, ["context"] = context });
        compile["id"] = id;
        compile["clear"] = clear;
        compile["context"] = context;
        return JsonSerializer.Serialize(compile);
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
        created.SetValue("moxygenRegexMatch", new Func<string, string, bool>(FormulaRuntime.MatchesValidationRegex));
        // Expose the parser and builtin tables so validation rules can add
        // ISNEW, ISCHANGED, PRIORVALUE and REGEX, which sformula lacks.
        const string anchor = "function traverseAndCreateFormula(";
        var bundle = ReadBundle().Replace(anchor, "moxygenSformulaInternals = { parse: _formula.parseFormula, types: _builtin.types, context: _builtin.context, build: _esformula.build, fields: _fieldExtraction.extractFields };\n" + anchor);
        // ISBLANK and ISNULL see the stored value even when blanks count as zero.
        bundle = bundle.Replace("var peg$f7 = function peg$f7() {\n    return '+';", "var peg$f7 = function peg$f7() {\n    return moxygenFeParsing ? '&' : '+';");
        bundle = bundle.Replace("var argument = traverseExpression(arg, typeDict, blankAsZero);",
            "var argument = traverseExpression(arg, typeDict, callee.name === 'ISBLANK' || callee.name === 'ISNULL' ? false : blankAsZero);");
        bundle = bundle.Replace("var peg$r4 = /^[^'\"\\\\\\0-\\x1F\\x7F]/;", "var peg$r4 = /^[^'\"\\\\\\0-\\x08\\x0B\\x0C\\x0E-\\x1F\\x7F]/;");
        created.Execute("var moxygenSformulaInternals = null; var moxygenFeParsing = false;");
        created.Execute(PatchWide15B(PatchLazyCalls(bundle)));
        created.Execute(ValidationAdapter);
        created.Execute(Wide4CAdapter);
        created.Execute(Wide8CAdapter);
        created.Execute(Wide12CAdapter);
        RegisterWide15B(created);
        RegisterFormulaEval(created);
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
  moxygenStrict = false;
  var req = JSON.parse(payload);
  try {
    var compiled = moxygenParse(req);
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
var moxygenCompiled = {};
function moxygenEvaluate(payload) {
  moxygenStrict = false;
  var req = JSON.parse(payload);
  try {
    if (req.clear) {
      moxygenCompiled = {};
    }
    var compiled = req.id ? moxygenCompiled[req.id] : undefined;
    if (!compiled) {
      if (req.formula === undefined) {
        return JSON.stringify({ ok: false, error: 'Formula is not compiled' });
      }
      compiled = moxygenParse(req);
      if (req.id) {
        moxygenCompiled[req.id] = compiled;
      }
    }
    moxygenStrict = !!req.strict;
    moxygenClock = req.clock || null;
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

    private const string ValidationAdapter = @"
var moxygenIsNew = '$moxygenIsNew';
var moxygenPrior = '$moxygenPrior';
var moxygenChanged = '$moxygenChanged';
function moxygenFn(args, impl) {
  return {
    type: { type: 'function', arguments: args.map(function (t) { return { argument: { type: t }, optional: false }; }), returns: { type: 'boolean' } },
    impl: impl
  };
}
if (moxygenSformulaInternals) {
  var regexFn = moxygenFn(['string', 'string'], function (text, pattern) {
    return moxygenRegexMatch(text == null ? '' : String(text), pattern == null ? '' : String(pattern));
  });
  moxygenSformulaInternals.types.REGEX = regexFn.type;
  moxygenSformulaInternals.context.REGEX = regexFn.impl;
}
function moxygenId(name, loc) { return { type: 'Identifier', name: name, loc: loc }; }
function moxygenMember(root, path, loc) {
  var node = moxygenId(root, loc);
  path.forEach(function (part) {
    node = { type: 'MemberExpression', computed: false, object: node, property: moxygenId(part, loc), optional: false, loc: loc };
  });
  return node;
}
function moxygenPath(node) {
  if (node.type === 'Identifier') { return [node.name]; }
  if (node.type === 'MemberExpression') { return moxygenPath(node.object).concat([node.property.name]); }
  throw new Error('Expected a field reference');
}
function moxygenExpect(node, count) {
  if (node.arguments.length !== count) { throw new Error(node.callee.name + ' expects ' + count + ' argument(s)'); }
}
function moxygenRewrite(node, types) {
  switch (node.type) {
    case 'UnaryExpression':
      node.argument = moxygenRewrite(node.argument, types);
      return node;
    case 'BinaryExpression':
    case 'LogicalExpression':
      node.left = moxygenRewrite(node.left, types);
      node.right = moxygenRewrite(node.right, types);
      return node;
    case 'CallExpression':
      var name = node.callee.name;
      if (name === 'ISNEW') {
        moxygenExpect(node, 0);
        return moxygenId(moxygenIsNew, node.loc);
      }
      if (name === 'PRIORVALUE') {
        moxygenExpect(node, 1);
        return moxygenMember(moxygenPrior, moxygenPath(node.arguments[0]), node.loc);
      }
      if (name === 'ISCHANGED') {
        moxygenExpect(node, 1);
        var path = moxygenPath(node.arguments[0]);
        var key = path.join('$');
        types[moxygenChanged].properties[key] = { type: 'boolean' };
        return moxygenMember(moxygenChanged, [key], node.loc);
      }
      node.arguments = node.arguments.map(function (arg) { return moxygenRewrite(arg, types); });
      return node;
    default:
      return node;
  }
}
function moxygenParse(req) {
  var options = moxygenOptions(req);
  if (!req.validation) {
    return sformula.parseSync(req.formula, options);
  }
  var types = Object.assign({}, options.inputTypes);
  types[moxygenIsNew] = { type: 'boolean' };
  types[moxygenPrior] = { type: 'object', sobject: 'Prior', properties: options.inputTypes };
  types[moxygenChanged] = { type: 'object', sobject: 'Changed', properties: {} };
  var ast = moxygenRewrite(moxygenSformulaInternals.parse(req.formula), types);
  options.inputTypes = types;
  return sformula.compileSync(ast, options);
}
";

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
