using System.Text;

namespace Apex.System;

// Custom setting and custom metadata accessors observed on a Salesforce org.
public partial class SObject
{
    // Fields an accessor counts as set even though they hold null. DML does not see them.
    private string[] Wide23DaccessorFields;
    private bool Wide23DaccessorLists;

    internal void Wide23DMarkAccessorFields(IEnumerable<string> names, bool listed)
    {
        Wide23DaccessorFields = names.ToArray();
        Wide23DaccessorLists = listed;
    }

    private bool Wide23DAccessorHas(string field) => Wide23DaccessorFields != null && field != null && Wide23DaccessorFields.Contains(field, StringComparer.OrdinalIgnoreCase);

    private void Wide23DListAccessorFields(Map<string, object> map)
    {
        if (Wide23DaccessorFields == null || !Wide23DaccessorLists) return;
        foreach (var name in Wide23DaccessorFields)
            if (!map.containsKey(name)) map.put(name, null);
    }

    internal void Wide23DScaleAccessorNumbers()
    {
        foreach (var key in fields.Keys.ToArray())
            if (fields[key] is decimal or int or long or double && key.EndsWith("__c", StringComparison.OrdinalIgnoreCase))
                fields[key] = Wide12CCompat.Scaled(SoqlCompat.Field(ApiName, key), fields[key]);
    }

    internal void Wide23DAttachAccessorParent(string relationship, SObject parent) => parents[relationship] = parent;
}

internal static partial class Wide16CSettings
{
    private static IEnumerable<DescribeFieldResult> Wide23DCustomFields(string type) =>
        (SoqlCompat.FieldsOf(type)?.Values ?? Enumerable.Empty<SObjectField>()).Select(f => f.getDescribe()).Where(f => f.isCustom()).DistinctBy(f => f.getName());

    internal static SObject Wide23DAccessor(SObject row, bool stored)
    {
        if (row == null) return null;
        var names = Wide23DCustomFields(row.ApiName).Select(f => f.getName()).Append("SetupOwnerId");
        if (stored)
        {
            if (row.Id != null) names = names.Append("Id");
            row.Wide23DScaleAccessorNumbers();
        }
        row.Wide23DMarkAccessorFields(names, stored);
        return row;
    }

    internal static bool Wide23DForeignListOwner(SObject r) => Text(r.GetStoredField("SetupOwnerId")) is { Length: >= 3 } id && id[..3] != "00D";

    internal static string Wide23DMovedOwner(SObject r, SObject prior)
    {
        if (prior == null || r.GetStoredField("SetupOwnerId") == null) return null;
        var key = OwnerKey(r);
        return key != null && key != OwnerKey(prior) ? key : null;
    }

    [ThreadStatic] private static HashSet<string> wide23DMoved;

    internal static void Wide23DMoving(SObject r) { if (r.Id != null) (wide23DMoved ??= new()).Add(r.Id.to15()); }

    internal static void Wide23DAfterUpdate(SObject record, SObject stored)
    {
        if (!IsSetting(stored) || !SchemaCatalog.IsHierarchyCustomSetting(stored.ApiName) || stored.Id == null || wide23DMoved?.Remove(stored.Id.to15()) != true) return;
        if (Level(OwnerOf(stored)) is { } level && ObjectMetadata.For(stored.ApiName)?.Label is { } label) stored.PutInternal("Name", label + " (" + level + ")");
    }

    // Rows from getInstance and getAll hold every field and cannot be changed.
    internal static T Wide23DMetadata<T>(T row) where T : SObject
    {
        if (row == null) return null;
        row = Truncate(row);
        if (ReferenceEquals(row, SoqlCompat.Stored(row.Id))) row = row.CopyRecord() as T ?? row;
        foreach (var hidden in Wide16CDescribe.NotOnMetadata) row.DropField(hidden);
        var names = new List<string> { "Id", "DeveloperName", "MasterLabel", "Label", "QualifiedApiName", "NamespacePrefix", "Language" };
        foreach (var f in Wide23DCustomFields(row.ApiName))
        {
            names.Add(f.getName());
            if (f.getType() != DisplayType.REFERENCE || row.GetStoredField(f.getName()) is not { } id) continue;
            var target = f.getReferenceTo().FirstOrDefault()?.ToString();
            if (target == null || !target.EndsWith("__mdt", StringComparison.OrdinalIgnoreCase) || SoqlCompat.Stored(id) is not { } parent) continue;
            var shown = SchemaCatalog.NewSObject(target);
            shown.PutInternal("DeveloperName", parent.GetStoredField("DeveloperName"));
            shown.FreezeForTrigger();
            row.Wide23DAttachAccessorParent(f.getRelationshipName(), shown);
        }
        row.Wide23DMarkAccessorFields(names, true);
        row.FreezeForTrigger();
        return row;
    }
}

public static partial class Wide5ALabels
{
    private static readonly global::System.Collections.Concurrent.ConcurrentDictionary<string, string> Wide23DLanguages = new(StringComparer.OrdinalIgnoreCase);

    private static readonly HashSet<string> Wide23DKnown = new(("en_US en_GB de es fr it ja sv ko zh_TW zh_CN pt_BR nl_NL da th fi ru es_MX no hu pl cs tr in ro vi uk iw el bg en_AU " +
        "ar sq af am hy eu bs ca hr et ka hi is ga lv lb lt mk ms mt mi sr sh sk sl ta tl cy fr_CA pt_PT ro_MD de_AT de_CH es_AR es_BO es_CL es_CO es_CR es_DO es_EC " +
        "es_GT es_HN es_NI es_PA es_PE es_PR es_PY es_SV es_US es_UY es_VE en_CA en_IN en_IE en_NZ en_SG en_ZA en_MY en_PH en_AE en_BE en_CY en_DE en_HK en_IL en_MT en_NL " +
        "fr_BE fr_CH fr_LU fr_MA it_CH nl_BE zh_CN_PINYIN zh_HK zh_MY zh_SG ar_AE ar_BH ar_DZ ar_EG ar_IQ ar_JO ar_KW ar_LB ar_LY ar_MA ar_OM ar_QA ar_SA ar_SD ar_SY ar_TN ar_YE " +
        "bn gu kn ml mr te ur pa fa sw ht ka kl rm ru_AM ru_BY ru_KG ru_KZ ru_LT ru_MD ru_PL ru_UA eo hmn haw sm ji xh zu").Split(' '), StringComparer.OrdinalIgnoreCase);

    public static void Wide23DRegisterLanguage(string name, string language) => Wide23DLanguages[name] = language;

    public static string get(string ns, string name) => Wide23DFind(ns, name);

    public static string get(string ns, string name, string language)
    {
        if (name == null) throw new NullPointerException("Argument 2 cannot be null");
        if (language == null) throw new NullPointerException("Argument 3 cannot be null");
        return Wide23DFind(ns, name);
    }

    public static bool translationExists(string ns, string name, string language)
    {
        get(ns, name, language);
        var declared = Wide23DLanguages.TryGetValue(name, out var l) ? l : "en_US";
        return string.Equals(Wide23DKnown.Contains(language) ? language : "en_US", declared, StringComparison.OrdinalIgnoreCase);
    }

    private static string Wide23DFind(string ns, string name)
    {
        if (name == null) throw new NullPointerException("Argument 2 cannot be null");
        var own = string.IsNullOrWhiteSpace(ns) || string.Equals(ns, ProjectNamespace.Prefix, StringComparison.OrdinalIgnoreCase);
        return own && Labels.TryGetValue(name, out var value) ? value : throw new InvalidParameterValueException("Invalid or non-existent label: " + name);
    }
}

public static partial class StaticDataLoader
{
    private static readonly Dictionary<string, string> Wide23DRefused = new(StringComparer.OrdinalIgnoreCase);

    [ThreadStatic] internal static bool Wide23DLoading;

    public static void Wide23DRegisterContentType(string name, string type) => Wide23DRefused[name] = type;

    private static List<List<string>> Wide23DRecords(string name)
    {
        if (!Embedded.ContainsKey(name) && Wide23DRefused.TryGetValue(name, out var type)) throw new TypeException("Content type not allowed for Test.loadData(): " + type);
        var text = Embedded.TryGetValue(name, out var content) ? content : string.Join("\n", Lines(name));
        var records = new List<List<string>>();
        var record = new List<string>();
        var current = new StringBuilder();
        bool quoted = false, any = false, closed = false;
        var line = 1;
        for (var i = 0; i < text.Length; i++)
        {
            var ch = text[i];
            var crlf = ch == '\r' && i + 1 < text.Length && text[i + 1] == '\n';
            var end = ch is '\n' or '\r';
            if (quoted)
            {
                if (ch == '"')
                {
                    if (i + 1 < text.Length && text[i + 1] == '"') { current.Append('"'); i++; }
                    else { quoted = false; closed = true; }
                    continue;
                }
                if (end) line++;
                if (crlf) { current.Append(ch); ch = text[++i]; }
                current.Append(ch);
                continue;
            }
            if (ch == ',' || end)
            {
                if (end)
                {
                    if (crlf) i++;
                    line++;
                    if (any) { record.add(current.ToString()); records.add(record); record = new List<string>(); }
                    current.Clear();
                    any = closed = false;
                }
                else { record.add(current.ToString()); current.Clear(); any = true; closed = false; }
                continue;
            }
            if (ch == '"')
            {
                if (closed || current.ToString().Trim().Length > 0)
                    throw new StringException($"CSV Parse error (line {line}): Found unescaped quote. A value with quote should be within a quote");
                quoted = any = true;
                continue;
            }
            if (!char.IsWhiteSpace(ch)) any = true;
            current.Append(ch);
        }
        if (quoted) throw new StringException($"CSV Parse error (line {line}): EOF reached before closing an opened quote");
        if (any) { record.add(current.ToString()); records.add(record); }
        if (records.Count < 2) throw new StringException("Static Resource has no content: " + name);
        return records;
    }

    private static void Wide23DCheckWidth(string name, int line, List<string> headers, List<string> values)
    {
        if (values.Count > headers.Count) throw new StringException($"Malformed CSV: '{name}' line {line} has {values.Count} columns, expected {headers.Count}");
    }
}
