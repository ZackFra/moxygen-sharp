using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Apex.System;

public sealed class ObjectMetadata
{
    private static readonly Dictionary<string, ObjectMetadata> Objects = new(StringComparer.OrdinalIgnoreCase);

    public string Label { get; set; }
    public string PluralLabel { get; set; }
    public FieldMetadata NameField { get; set; }

    public static void Register(string objectName, string json) =>
        Objects[objectName] = JsonSerializer.Deserialize<ObjectMetadata>(json);

    internal static ObjectMetadata For(string objectName) =>
        objectName != null && Objects.TryGetValue(objectName, out var metadata) ? metadata : null;
}

// Attributes declared in custom field metadata. DML enforcement reads these
// declared values only.
public sealed class FieldMetadata
{
    public string Type { get; set; }
    public string Label { get; set; }
    public string InlineHelpText { get; set; }
    public string DefaultValue { get; set; }
    public string DisplayFormat { get; set; }
    public string DeleteConstraint { get; set; }
    public int? Length { get; set; }
    public int? Precision { get; set; }
    public int? RelationshipOrder { get; set; }
    public long? StartingNumber { get; set; }
    public bool Required { get; set; }
    public bool Unique { get; set; }
    public bool CaseSensitive { get; set; }
    public bool ExternalId { get; set; }
    public bool Restricted { get; set; }
    public bool Reparentable { get; set; }
    public bool WriteRequiresMasterRead { get; set; }
    public bool IsNameField { get; set; }

    internal bool AutoNumber => string.Equals(Type, "AutoNumber", StringComparison.OrdinalIgnoreCase);
    internal bool Is(string type) => string.Equals(Type, type, StringComparison.OrdinalIgnoreCase);

    public static FieldMetadata Parse(string json) => json == null ? null : JsonSerializer.Deserialize<FieldMetadata>(json);
}

internal static class FieldDefaults
{
    private static readonly Regex Quoted = new(@"^(?:""([^""\\]*)""|'([^'\\]*)')$", RegexOptions.Compiled);
    private static readonly Dictionary<string, FormulaDefinition> Compiled = new(StringComparer.OrdinalIgnoreCase);

    internal static bool TryLiteral(string text, DisplayType type, out object value)
    {
        value = null;
        text = text?.Trim();
        if (string.IsNullOrEmpty(text))
        {
            return false;
        }

        switch (type)
        {
            case DisplayType.BOOLEAN:
                if (bool.TryParse(text, out var flag))
                {
                    value = flag;
                    return true;
                }

                return false;
            case DisplayType.DOUBLE or DisplayType.CURRENCY or DisplayType.PERCENT or DisplayType.INTEGER or DisplayType.LONG:
                if (decimal.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var number))
                {
                    value = number;
                    return true;
                }

                return false;
            case DisplayType.DATE or DisplayType.DATETIME or DisplayType.TIME:
                return false;
            default:
                var match = Quoted.Match(text);
                if (match.Success)
                {
                    value = match.Groups[1].Success ? match.Groups[1].Value : match.Groups[2].Value;
                    return true;
                }

                return false;
        }
    }

    internal static object Evaluate(DescribeFieldResult field, SObject record)
    {
        var formula = field.getDefaultValueFormula();
        if (formula == null)
        {
            return field.getDefaultValue();
        }

        var objectName = field.getSObjectType()?.ToString() ?? record?.ApiName;
        var key = objectName + "." + field.getName() + ":" + formula;
        if (!Compiled.TryGetValue(key, out var definition))
        {
            definition = FormulaRuntime.CompileDefault(objectName, field.getName(), formula, field.getType(), field.getScale());
            Compiled[key] = definition;
        }

        var result = FormulaRuntime.Evaluate(record ?? SchemaCatalog.NewSObject(objectName), definition);
        return result.Supported ? result.Value : null;
    }
}

public static partial class FormulaRuntime
{
    internal static FormulaDefinition CompileDefault(string objectName, string fieldName, string text, DisplayType type, int scale)
    {
        var formula = NormalizeFormula(text, objectName);
        var inputTypes = BuildInputTypes(objectName, formula);
        var compiled = SformulaHost.TryCompile(formula, inputTypes, false, ReturnType(type), ScaleOption(scale), out var fields);
        return new FormulaDefinition
        {
            ObjectName = objectName,
            FieldName = "defaultValue:" + fieldName,
            Formula = formula,
            ResultType = type,
            Scale = scale,
            ReferencedFields = fields ?? Array.Empty<string>(),
            InputTypes = inputTypes,
            Supported = compiled
        };
    }
}

public partial class DescribeFieldResult
{
    private FieldMetadata metadata;
    private bool metadataLoaded;

    internal FieldMetadata Metadata
    {
        get
        {
            if (!metadataLoaded)
            {
                metadata = @field.Metadata ?? (IsPlainName ? ObjectMetadata.For(objectType?.ToString())?.NameField : null);
                metadataLoaded = true;
            }

            return metadata;
        }
    }

    private bool IsNumeric => @field.Type is DisplayType.DOUBLE or DisplayType.CURRENCY or DisplayType.PERCENT;
    private bool IsLongText => Metadata != null && (Metadata.Is("LongTextArea") || Metadata.Is("Html"));
    private bool IsId => string.Equals(@field.Name, "Id", StringComparison.OrdinalIgnoreCase);

    public string getLabel() => Metadata?.Label ?? (@field.Name == "Name" && objectType?.ToString() is "Contact" or "Lead" or "User" ? "Full Name" : Metadata != null ? @field.Name : StandardFieldDescribe.Label(objectType?.ToString(), @field.Name));
    private StandardFieldDescribe.Entry Standard => Metadata == null ? StandardFieldDescribe.Find(objectType?.ToString(), @field.Name) : null;
    public string getLocalName() => @field.Name;
    public SObjectField getSObjectField() => objectType?.getDescribe().fields.getMap().get(@field.Name) ?? new SObjectField(this);

    public bool isNillable()
    {
        var meta = Metadata;
        if (meta == null || meta.IsNameField)
        {
            return @field.Nillable && !StandardDescribe.Required(objectType?.ToString(), @field.Name);
        }

        return @field.Nillable && !meta.Required && !field.MasterDetail && !meta.AutoNumber && @field.Type != DisplayType.BOOLEAN;
    }

    internal bool SchemaCreateable => @field.Createable && !isCalculated() && !isAutoNumber() && !IsId && @field.Name is not ("ReplayId" or "EventUuid");
    internal bool SchemaUpdateable => @field.Updateable && SchemaCreateable;
    internal bool InternalCreateable => SchemaCreateable && SecurityRuntime.CanField(this, AccessOp.Create);
    internal bool InternalUpdateable => SchemaUpdateable && SecurityRuntime.CanField(this, AccessOp.Edit);
    private bool IsSystemManaged => StandardDescribe.ReadOnly(objectType?.ToString(), @field.Name) || @field.Type == DisplayType.ADDRESS || @field.Name is "CreatedDate" or "CreatedById" or "LastModifiedDate" or "LastModifiedById" or "SystemModstamp" or "IsDeleted" or "LastActivityDate" or "LastViewedDate" or "LastReferencedDate";
    public bool isCreateable() => SchemaCreateable && !IsSystemManaged && SecurityRuntime.CanField(this, AccessOp.Create);
    public bool isUpdateable() => SchemaUpdateable && !IsSystemManaged && SecurityRuntime.CanField(this, AccessOp.Edit);
    public bool isFilterable() => !IsLongText && !(field.Name == "Description" && objectType?.ToString() is "Account" or "Contact" or "Lead" or "Opportunity" or "Case" or "Campaign" or "Task" or "Event");
    public bool isSortable() => !IsLongText && !(Metadata != null && field.Type == DisplayType.MULTIPICKLIST);
    public bool isAggregatable() => !IsLongText && field.Type is not (DisplayType.BASE64 or DisplayType.ENCRYPTEDSTRING);

    public int getLength()
    {
        var meta = Metadata;
        if (meta != null)
        {
            if (meta.Length is > 0)
            {
                return meta.Length.Value;
            }

            if (meta.AutoNumber) return 30;
            if (meta.IsNameField) return 80;
            if (isCalculated() && field.Type == DisplayType.STRING) return 1300;
            if (IsLongText) return 32768;
        }

        if (Standard is { Length: > 0 } known && field.Type.ToString().Equals(known.Type, StringComparison.OrdinalIgnoreCase)) return known.Length;
        if (field.Name == "Description" && objectType?.ToString() is "Account" or "Contact" or "Lead" or "Opportunity" or "Case" or "Campaign" or "Task" or "Event") return 32000;
        if (StandardDescribe.Length(objectType?.ToString(), field.Name) is > 0 and var standardLength) return standardLength;

        return field.Type switch
        {
            DisplayType.STRING or DisplayType.TEXTAREA or DisplayType.PICKLIST or DisplayType.COMBOBOX or DisplayType.URL => 255,
            DisplayType.MULTIPICKLIST => 4099,
            DisplayType.EMAIL => 80,
            DisplayType.PHONE => 40,
            DisplayType.ENCRYPTEDSTRING => 175,
            DisplayType.ID or DisplayType.REFERENCE => 18,
            _ => 0
        };
    }

    public int getByteLength() => field.Type is DisplayType.ID or DisplayType.REFERENCE ? getLength() : getLength() * 3;

    // Fields without metadata keep the historical default of 18.
    public int getPrecision()
    {
        var meta = Metadata;
        if (meta == null)
        {
            return 18;
        }

        return IsNumeric ? meta.Precision ?? 18 : 0;
    }

    public int getDigits() => field.Type switch
    {
        DisplayType.INTEGER => Standard is { Digits: > 0 } known ? known.Digits : 8,
        DisplayType.LONG => 18,
        _ => 0
    };

    public SoapType getSoapType() => field.Type switch
    {
        DisplayType.BOOLEAN => SoapType.BOOLEAN,
        DisplayType.INTEGER => SoapType.INTEGER,
        DisplayType.LONG => SoapType.LONG,
        DisplayType.DOUBLE or DisplayType.CURRENCY or DisplayType.PERCENT => SoapType.DOUBLE,
        DisplayType.DATE => SoapType.DATE,
        DisplayType.DATETIME => SoapType.DATETIME,
        DisplayType.TIME => SoapType.TIME,
        DisplayType.ID or DisplayType.REFERENCE => SoapType.ID,
        DisplayType.BASE64 => SoapType.BASE64BINARY,
        DisplayType.ADDRESS => SoapType.ADDRESS,
        DisplayType.LOCATION => SoapType.LOCATION,
        DisplayType.ANYTYPE => SoapType.ANYTYPE,
        _ => SoapType.STRING
    };

    public bool isAutoNumber() => Metadata?.AutoNumber == true;
    public bool isUnique() => IsId || Metadata?.Unique == true;
    public bool isCaseSensitive() => IsId || Metadata?.CaseSensitive == true;
    public bool isExternalID() => Metadata?.ExternalId == true;
    public bool isIdLookup() => IsId || isExternalID() || isAutoNumber() || (IsPlainName && Metadata != null) || IsStandardIdLookup();
    public bool isRestrictedPicklist() => Metadata?.Restricted == true || AddressKind > 0;
    public string getInlineHelpText() => Metadata?.InlineHelpText;

    public object getDefaultValue()
    {
        if (isCalculated())
        {
            return null;
        }

        if (AddressKind == 1) return StateCountryPicklists.DefaultCode;
        if (StandardValueSets.TryDeclaredDefault(field, out var declared)) return declared;
        if (!string.IsNullOrWhiteSpace(field.PicklistDefault))
        {
            return field.PicklistDefault;
        }

        return FieldDefaults.TryLiteral(Metadata?.DefaultValue, field.Type, out var value) ? value : StandardPicklistDefault();
    }

    public string getDefaultValueFormula()
    {
        var text = Metadata?.DefaultValue;
        return text == null || isCalculated() || FieldDefaults.TryLiteral(text, field.Type, out _) ? null : text;
    }

    public bool isDefaultedOnCreate() =>
        getDefaultValue() != null || getDefaultValueFormula() != null || (Metadata != null && field.Type == DisplayType.BOOLEAN && !isCalculated());

    public bool isHtmlFormatted() => Metadata?.Is("Html") == true || (isCalculated() && field.Formula?.Contains("IMAGE(", StringComparison.OrdinalIgnoreCase) == true);
    public bool isEncrypted() => Metadata?.Is("EncryptedText") == true || field.Type == DisplayType.ENCRYPTEDSTRING;
    public bool isCascadeDelete() => field.MasterDetail || string.Equals(Metadata?.DeleteConstraint, "Cascade", StringComparison.OrdinalIgnoreCase);
    public bool isRestrictedDelete() => string.Equals(Metadata?.DeleteConstraint, "Restrict", StringComparison.OrdinalIgnoreCase);
    public int? getRelationshipOrder() => field.MasterDetail ? Metadata?.RelationshipOrder ?? 0 : null;
    public bool isWriteRequiresMasterRead() => Metadata?.WriteRequiresMasterRead == true;
    public bool isNamePointing() => field.ReferenceTo?.Contains(',') == true;
    public bool isPermissionable() => isCustom() && !field.MasterDetail && Metadata?.Required != true;
    public bool isDeprecatedAndHidden() => false;
    public bool isHighScaleNumber() => false;
    public bool isAiPredictionField() => false;
    public bool isSearchPrefilterable() => false;
    public string getCompoundFieldName() => null;
    public string getReferenceTargetField() => null;
}
