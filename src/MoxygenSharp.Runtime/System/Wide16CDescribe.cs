using System.Text;

namespace Apex.System;

// Describe results for custom objects, custom fields and compound fields, as observed on a live org.
internal static class Wide16CDescribe
{
    internal static readonly Dictionary<string, string> SystemLabels = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Id"] = "Record ID", ["OwnerId"] = "Owner ID", ["CreatedDate"] = "Created Date", ["CreatedById"] = "Created By ID",
        ["LastModifiedDate"] = "Last Modified Date", ["LastModifiedById"] = "Last Modified By ID",
        ["SystemModstamp"] = "System Modstamp", ["IsDeleted"] = "Deleted",
    };

    internal static readonly HashSet<string> NotOnMetadata = new(StringComparer.OrdinalIgnoreCase)
        { "OwnerId", "RecordTypeId", "CreatedDate", "CreatedById", "LastModifiedDate", "LastModifiedById", "IsDeleted", "Name" };

    private static readonly string[] AddressParts = { "GeocodeAccuracy", "PostalCode", "CountryCode", "StateCode", "Longitude", "Latitude", "Country", "Street", "State", "City" };

    internal static bool IsMetadata(string o) => o != null && o.EndsWith("__mdt", StringComparison.OrdinalIgnoreCase);

    // A custom object declared in metadata, excluding custom settings.
    internal static bool IsDeclared(string o) =>
        o != null && o.EndsWith("__c", StringComparison.OrdinalIgnoreCase) && ObjectMetadata.For(o) != null && string.IsNullOrEmpty(SchemaCatalog.GetCustomSettingsType(o));

    internal static bool Hidden(string o, string f)
    {
        if (o == null || f == null || !o.Contains("__")) return false;
        if (IsMetadata(o)) return NotOnMetadata.Contains(f) && ObjectMetadata.For(o) != null;
        return f is "OwnerId" or "RecordTypeId" && !string.IsNullOrEmpty(SchemaCatalog.GetCustomSettingsType(o));
    }

    internal static bool Unsearchable(string o) => IsDeclared(o) && ObjectMetadata.For(o) is { NameField: not null, EnableSearch: false };

    internal static string AddressOf(SObjectType owner, string f)
    {
        var o = owner?.ToString();
        if (o == null || f == null || o.Contains("__") || f.Contains("__")) return null;
        foreach (var part in AddressParts)
        {
            if (!f.EndsWith(part, StringComparison.Ordinal)) continue;
            var stem = f[..^part.Length];
            if (stem.Length == 0 && o is not ("Lead" or "User")) return null;
            var whole = owner.getDescribe().fields.getMap().get(stem + "Address")?.getDescribe();
            return whole != null && whole.getType() == DisplayType.ADDRESS ? whole.getName() : null;
        }
        return null;
    }

    internal static void CheckId(string o, string prefix, ID id)
    {
        if (id == null || SecurityRuntime.InEngine || string.IsNullOrEmpty(prefix) || prefix == "000") return;
        var given = id.ToString()[..3];
        // Local custom prefixes differ from the org's, so only a known standard prefix is rejected.
        if (given == prefix || given[0] is 'a' or 'm' or 'e' || given == "000") return;
        var other = SchemaCatalog.OwnerOfPrefix(given);
        if (other != null && !other.Contains("__") && (!o.Contains("__") || IsDeclared(o)))
            throw new SObjectException("Invalid Id for " + o);
    }

    internal sealed class Text
    {
        private readonly StringBuilder b;
        internal Text(string type) => b = new StringBuilder("Schema." + type + "[");
        internal Text Add(string key, object value)
        {
            b.Append(key).Append('=').Append(value switch { null => "null", bool flag => flag ? "true" : "false", _ => value.ToString() }).Append(';');
            return this;
        }
        public override string ToString() => b.Append(']').ToString();
    }
}

public static partial class SchemaCatalog
{
    internal static string OwnerOfPrefix(string prefix) => PrefixToName.TryGetValue(prefix, out var name) ? name : null;
}

public sealed partial class ObjectMetadata
{
    public bool EnableSearch { get; set; }
}

public partial class DescribeFieldResult
{
    private string Owner => objectType?.ToString() ?? @field.ObjectName;
    private bool IsGeo => @field.Metadata != null && @field.Metadata.Is("Location");
    private bool OnMetadata => Wide16CDescribe.IsMetadata(Owner);

    private string systemLabel;
    private bool systemKnown;
    private string SystemLabel
    {
        get
        {
            if (!systemKnown)
            {
                systemLabel = @field.Metadata == null && @field.Name != null && Wide16CDescribe.SystemLabels.TryGetValue(@field.Name, out var l) && Wide16CDescribe.IsDeclared(Owner) ? l : null;
                systemKnown = true;
            }
            return systemLabel;
        }
    }

    private DescribeFieldResult geo;
    private bool geoKnown;
    private DescribeFieldResult GeoParent
    {
        get
        {
            if (!geoKnown)
            {
                geoKnown = true;
                var n = @field.Name;
                if (@field.Metadata == null && n != null && (n.EndsWith("__Latitude__s", StringComparison.OrdinalIgnoreCase) || n.EndsWith("__Longitude__s", StringComparison.OrdinalIgnoreCase)))
                {
                    var parent = objectType?.getDescribe().fields.getMap().get(n[..n.LastIndexOf("__", n.Length - 4, StringComparison.Ordinal)] + "__c")?.getDescribe();
                    if (parent?.IsGeo == true) geo = parent;
                }
            }
            return geo;
        }
    }

    private string Wide16CLabel() => SystemLabel ?? (GeoParent is { } p ? p.getLabel() + (@field.Name.EndsWith("__Latitude__s", StringComparison.OrdinalIgnoreCase) ? " (Latitude)" : " (Longitude)") : null);

    private bool? Wide16CGroupable()
    {
        if (IsGeo || GeoParent != null) return false;
        var meta = Metadata;
        if (meta == null) return null;
        if (meta.AutoNumber || IsNumeric || @field.Type == DisplayType.TIME) return false;
        if (isCalculated() && @field.Type == DisplayType.STRING) return false;
        if (meta.Is("TextArea")) return true;
        return null;
    }

    private bool? Wide16CAggregatable()
    {
        if (IsGeo) return false;
        if (@field.Type == DisplayType.BOOLEAN && (Metadata != null || SystemLabel != null)) return false;
        if (Metadata != null && @field.Type is DisplayType.TIME or DisplayType.MULTIPICKLIST) return false;
        return null;
    }

    private int? Wide16CPrecision()
    {
        if (SystemLabel != null) return 0;
        if (GeoParent is { } p) return p.InternalScale + 3;
        var meta = Metadata;
        if (meta == null) return null;
        if (@field.Type == DisplayType.MULTIPICKLIST) return 4;
        if (IsNumeric && !string.IsNullOrWhiteSpace(@field.Formula)) return 18;
        if (IsRollup() && @field.SummarizedField is { } s && s.IndexOf('.') is > 0 and var dot && SchemaCatalog.Contains(s[..dot])
            && SoqlCompat.Field(s[..dot], s[(dot + 1)..]) is { Metadata.Precision: { } precision }) return precision;
        return null;
    }

    private bool Wide16CDefaulted() => SystemLabel != null || Metadata is { } m && (m.AutoNumber || m.IsNameField || @field.Type == DisplayType.BOOLEAN);

    private bool Wide16CPrefilterable() => Metadata != null && @field.Type == DisplayType.REFERENCE && string.Equals(@field.ReferenceTo, "Account", StringComparison.OrdinalIgnoreCase);

    public override string ToString() => new Wide16CDescribe.Text("DescribeFieldResult")
        .Add("getByteLength", getByteLength()).Add("getCalculatedFormula", getCalculatedFormula()).Add("getCompoundFieldName", getCompoundFieldName())
        .Add("getController", getController()).Add("getDataTranslationEnabled", null).Add("getDefaultValue", getDefaultValue())
        .Add("getDefaultValueFormula", getDefaultValueFormula()).Add("getDigits", getDigits()).Add("getFilteredLookupInfo", null)
        .Add("getInlineHelpText", getInlineHelpText()).Add("getLabel", getLabel()).Add("getLength", getLength()).Add("getLocalName", getLocalName())
        .Add("getMask", null).Add("getMaskType", null).Add("getName", getName()).Add("getPrecision", getPrecision())
        .Add("getReferenceTargetField", getReferenceTargetField()).Add("getRelationshipName", getRelationshipName())
        .Add("getRelationshipOrder", getRelationshipOrder()).Add("getScale", getScale()).Add("getSoapType", getSoapType())
        .Add("getSobjectField", getName()).Add("getSObjectType", Owner).Add("getType", getType())
        .Add("isAccessible", isAccessible()).Add("isAggregatable", isAggregatable()).Add("isAiPredictionField", false).Add("isAutoNumber", isAutoNumber())
        .Add("isCalculated", isCalculated()).Add("isCascadeDelete", isCascadeDelete()).Add("isCaseSensitive", isCaseSensitive())
        .Add("isCreateable", isCreateable()).Add("isCustom", isCustom()).Add("isDefaultedOnCreate", isDefaultedOnCreate())
        .Add("isDependentPicklist", isDependentPicklist()).Add("isDeprecatedAndHidden", false).Add("isDisplayLocationInDecimal", false).Add("isEncrypted", isEncrypted())
        .Add("isExternalId", isExternalID()).Add("isFilterable", isFilterable()).Add("isFormulaTreatNullNumberAsZero", isFormulaTreatNullNumberAsZero())
        .Add("isGroupable", isGroupable()).Add("isHighScaleNumber", false).Add("isHtmlFormatted", isHtmlFormatted()).Add("isIdLookup", isIdLookup())
        .Add("isNameField", isNameField()).Add("isNamePointing", isNamePointing()).Add("isNillable", isNillable())
        .Add("isPermissionable", isPermissionable()).Add("isQueryByDistance", isQueryByDistance()).Add("isRestrictedDelete", isRestrictedDelete())
        .Add("isSearchPrefilterable", isSearchPrefilterable()).Add("isSortable", isSortable()).Add("isUnique", isUnique())
        .Add("isUpdateable", isUpdateable()).Add("isWriteRequiresMasterRead", isWriteRequiresMasterRead()).ToString();
}

public partial class DescribeSObjectResult
{
    public override string ToString() => new Wide16CDescribe.Text("DescribeSObjectResult")
        .Add("getAssociateEntityType", getAssociateEntityType()).Add("getAssociateParentEntity", getAssociateParentEntity())
        .Add("getDataTranslationEnabled", null).Add("getDefaultImplementation", null).Add("getHasSubtypes", hasSubtypes())
        .Add("getImplementedBy", null).Add("getImplementsInterfaces", null).Add("getIsInterface", false).Add("getIsSubtype", isSubtype())
        .Add("getKeyPrefix", getKeyPrefix()).Add("getLabel", getLabel()).Add("getLabelPlural", getLabelPlural()).Add("getName", getName())
        .Add("getRecordTypeInfosByDeveloperName", "{" + string.Join(", ", getRecordTypeInfosByDeveloperName().Select(p => p.Key + "=" + p.Value)) + "}")
        .Add("getSObjectDescribeOption", getSObjectDescribeOption())
        .Add("isAccessible", isAccessible()).Add("isCreateable", isCreateable()).Add("isCustom", isCustom()).Add("isCustomSetting", isCustomSetting())
        .Add("isDeletable", isDeletable()).Add("isDeprecatedAndHidden", false).Add("isFeedEnabled", isFeedEnabled()).Add("isMergeable", isMergeable())
        .Add("isMruEnabled", isMruEnabled()).Add("isQueryable", isQueryable()).Add("isSearchable", isSearchable())
        .Add("isUndeletable", isUndeletable()).Add("isUpdateable", isUpdateable()).ToString();
}

public partial class RecordTypeInfo
{
    public override string ToString() => new Wide16CDescribe.Text("RecordTypeInfo")
        .Add("getDeveloperName", getDeveloperName()).Add("getName", getName()).Add("getRecordTypeId", getRecordTypeId())
        .Add("isActive", isActive()).Add("isAvailable", isAvailable()).Add("isDefaultRecordTypeMapping", isDefaultRecordTypeMapping())
        .Add("isMaster", isMaster()).ToString();
}

public partial class ChildRelationship
{
    public override string ToString() => new Wide16CDescribe.Text("ChildRelationship")
        .Add("getChildSObject", def.ChildObject).Add("getField", def.FieldName).Add("getJunctionIdListNames", "(" + string.Join(", ", getJunctionIdListNames()) + ")")
        .Add("getRelationshipName", getRelationshipName()).Add("isCascadeDelete", isCascadeDelete()).Add("isDeprecatedAndHidden", false)
        .Add("isRestrictedDelete", isRestrictedDelete()).ToString();
}

public partial class Schema
{
    public partial class PicklistEntry
    {
        public override string ToString() => new Wide16CDescribe.Text("PicklistEntry")
            .Add("getLabel", label).Add("getValue", value).Add("isActive", active).Add("isDefaultValue", defaultValue).ToString();
    }
}
