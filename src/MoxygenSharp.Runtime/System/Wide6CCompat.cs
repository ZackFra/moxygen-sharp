namespace Apex.System
{
    public static partial class SchemaCatalog
    {
        private static void RegisterEntityParticle() => AddGenerated("EntityParticle", "0Nv", false, () => new Apex.SObjects.EntityParticle(),
            Field("EntityParticle", "DurableId", DisplayType.STRING),
            Field("EntityParticle", "QualifiedApiName", DisplayType.STRING),
            Field("EntityParticle", "DeveloperName", DisplayType.STRING),
            Field("EntityParticle", "MasterLabel", DisplayType.STRING),
            Field("EntityParticle", "Label", DisplayType.STRING),
            Field("EntityParticle", "DataType", DisplayType.STRING),
            Field("EntityParticle", "ValueTypeId", DisplayType.STRING),
            Field("EntityParticle", "ExtraTypeInfo", DisplayType.STRING),
            Field("EntityParticle", "RelationshipName", DisplayType.STRING),
            Field("EntityParticle", "ReferenceTargetField", DisplayType.STRING),
            Field("EntityParticle", "InlineHelpText", DisplayType.STRING),
            Field("EntityParticle", "NamespacePrefix", DisplayType.STRING),
            Field("EntityParticle", "Length", DisplayType.INTEGER),
            Field("EntityParticle", "Precision", DisplayType.INTEGER),
            Field("EntityParticle", "Scale", DisplayType.INTEGER),
            Field("EntityParticle", "Digits", DisplayType.INTEGER),
            Field("EntityParticle", "ByteLength", DisplayType.INTEGER),
            Field("EntityParticle", "IsCreatable", DisplayType.BOOLEAN),
            Field("EntityParticle", "IsUpdatable", DisplayType.BOOLEAN),
            Field("EntityParticle", "IsCalculated", DisplayType.BOOLEAN),
            Field("EntityParticle", "IsHighScaleNumber", DisplayType.BOOLEAN),
            Field("EntityParticle", "IsHtmlFormatted", DisplayType.BOOLEAN),
            Field("EntityParticle", "IsNameField", DisplayType.BOOLEAN),
            Field("EntityParticle", "IsNillable", DisplayType.BOOLEAN),
            Field("EntityParticle", "IsWorkflowFilterable", DisplayType.BOOLEAN),
            Field("EntityParticle", "IsCompactLayoutable", DisplayType.BOOLEAN),
            Field("EntityParticle", "IsUnique", DisplayType.BOOLEAN),
            Field("EntityParticle", "IsAutonumber", DisplayType.BOOLEAN),
            Field("EntityParticle", "IsCaseSensitive", DisplayType.BOOLEAN),
            Field("EntityParticle", "IsDefaultedOnCreate", DisplayType.BOOLEAN),
            Field("EntityParticle", "IsDependentPicklist", DisplayType.BOOLEAN),
            Field("EntityParticle", "IsEncrypted", DisplayType.BOOLEAN),
            Field("EntityParticle", "IsIdLookup", DisplayType.BOOLEAN),
            Field("EntityParticle", "IsLayoutable", DisplayType.BOOLEAN),
            Field("EntityParticle", "IsPermissionable", DisplayType.BOOLEAN),
            Field("EntityParticle", "IsCompound", DisplayType.BOOLEAN),
            Field("EntityParticle", "IsComponent", DisplayType.BOOLEAN),
            Field("EntityParticle", "IsApiFilterable", DisplayType.BOOLEAN),
            Field("EntityParticle", "IsApiSortable", DisplayType.BOOLEAN),
            Field("EntityParticle", "IsApiGroupable", DisplayType.BOOLEAN),
            Field("EntityParticle", "IsDisplayLocationInDecimal", DisplayType.BOOLEAN),
            Field("EntityParticle", "IsFieldHistoryTracked", DisplayType.BOOLEAN),
            Field("EntityParticle", "EntityDefinitionId", DisplayType.REFERENCE, "EntityDefinition", "EntityDefinition"),
            Field("EntityParticle", "FieldDefinitionId", DisplayType.REFERENCE, "FieldDefinition", "FieldDefinition"));
    }

    public static partial class CorpusApiRuntime
    {
        private static readonly HashSet<string> SeededParticles = new(StringComparer.OrdinalIgnoreCase);

        private static void PrepareParticles(string soql, Map<string, object> binds)
        {
            if (soql == null || soql.IndexOf("EntityParticle", StringComparison.OrdinalIgnoreCase) < 0 || !SoqlCompat.Same(DataCompatRuntime.FromObject(soql), "EntityParticle")) return;
            SeedEntities();
            var owners = new HashSet<string>(Owners(soql, binds), StringComparer.OrdinalIgnoreCase);
            foreach (var literal in Literals(soql, binds))
            {
                var dot = literal.IndexOf('.');
                if (dot > 0 && Entities.ContainsKey(literal[..dot])) owners.Add(literal[..dot]);
            }
            foreach (var owner in owners) SeedParticles(owner);
        }

        private static readonly global::System.Text.RegularExpressions.Regex DurableFilter = new(@"(?<![\w.])DurableId\s*(?:=|IN)\s*(?::\s*(?<bind>\w+)|'(?<lit>[^']*)')",
            global::System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        // Metadata relationships hold a FieldDefinition row id locally, where the org holds its DurableId.
        public static string ParticleDurableIds(string soql, ref Map<string, object> binds)
        {
            if (soql == null || soql.IndexOf("EntityParticle", StringComparison.OrdinalIgnoreCase) < 0 || !SoqlCompat.Same(DataCompatRuntime.FromObject(soql), "EntityParticle")) return AccessQuery(soql, ref binds);
            static string Durable(object v)
            {
                var text = v?.ToString();
                if (text == null || text.Length is not (15 or 18) || text.Contains('.')) return text;
                SObject row;
                try { row = Stored(DataCompatRuntime.AsId(text)); } catch (global::System.Exception) { return text; }
                return row != null && SoqlCompat.Same(row.ApiName, "FieldDefinition") ? row.GetStoredField("DurableId") as string ?? text : text;
            }
            var source = binds;
            var result = DurableFilter.Replace(soql, m =>
            {
                if (m.Groups["lit"].Success) return m.Value.Replace("'" + m.Groups["lit"].Value + "'", "'" + Durable(m.Groups["lit"].Value) + "'");
                var key = m.Groups["bind"].Value;
                if (source == null || !source.TryGetValue(key, out var v) || v == null) return m.Value;
                var copy = new Map<string, object>();
                foreach (var pair in source) copy[pair.Key] = pair.Value;
                source = copy;
                source[key] = v is global::System.Collections.IEnumerable many and not string ? new List<string>(many.Cast<object>().Select(Durable)) : Durable(v);
                return m.Value;
            });
            binds = source;
            return result;
        }

        private static void SeedParticles(string owner)
        {
            owner = Entities.Keys.First(k => SoqlCompat.Same(k, owner));
            if (!SeededParticles.Add(owner)) return;
            SeedFields(owner);
            var definitions = new Dictionary<string, ID>(StringComparer.OrdinalIgnoreCase);
            foreach (var d in All("FieldDefinition"))
                if (d.GetStoredField("DurableId") is string key) definitions[key] = d.Id;
            foreach (var token in SchemaCatalog.GetType(owner).fields.getMap().Values)
            {
                var f = token.getDescribe();
                var id = owner + "." + f.getName();
                Store("EntityParticle", ("DurableId", id), ("QualifiedApiName", f.getName()), ("DeveloperName", Developer(f.getName())),
                    ("EntityDefinitionId", Entities[owner]), ("FieldDefinitionId", definitions.GetValueOrDefault(id)),
                    ("MasterLabel", f.getLabel()), ("Label", f.getLabel()), ("Length", f.getLength()), ("Precision", f.getPrecision()),
                    ("Scale", f.getScale()), ("Digits", 0), ("ByteLength", f.getLength() * 3), ("DataType", f.getType().ToString().ToLowerInvariant()),
                    ("ValueTypeId", ParticleValueType(f.getType())), ("RelationshipName", f.getRelationshipName()), ("InlineHelpText", f.getInlineHelpText()),
                    ("IsCreatable", f.isCreateable()),
                    ("IsUpdatable", f.isUpdateable()),
                    ("IsCalculated", f.isCalculated()),
                    ("IsHighScaleNumber", false),
                    ("IsHtmlFormatted", f.isHtmlFormatted()),
                    ("IsNameField", f.isNameField()),
                    ("IsNillable", f.isNillable()),
                    ("IsWorkflowFilterable", false),
                    ("IsCompactLayoutable", false),
                    ("IsUnique", false),
                    ("IsAutonumber", false),
                    ("IsCaseSensitive", false),
                    ("IsDefaultedOnCreate", false),
                    ("IsDependentPicklist", false),
                    ("IsEncrypted", false),
                    ("IsIdLookup", false),
                    ("IsLayoutable", false),
                    ("IsPermissionable", false),
                    ("IsCompound", f.getType() is DisplayType.ADDRESS or DisplayType.LOCATION),
                    ("IsComponent", false),
                    ("IsApiFilterable", f.isFilterable()),
                    ("IsApiSortable", f.isSortable()),
                    ("IsApiGroupable", f.isGroupable()),
                    ("IsDisplayLocationInDecimal", false),
                    ("IsFieldHistoryTracked", false));
            }
        }

        private static string ParticleValueType(DisplayType t) => t switch
        {
            DisplayType.ID or DisplayType.REFERENCE => "id",
            DisplayType.BOOLEAN => "boolean",
            DisplayType.INTEGER => "integer",
            DisplayType.LONG => "long",
            DisplayType.DOUBLE or DisplayType.CURRENCY or DisplayType.PERCENT => "double",
            DisplayType.DATE => "date",
            DisplayType.DATETIME => "dateTime",
            DisplayType.TIME => "time",
            DisplayType.ADDRESS => "address",
            DisplayType.LOCATION => "location",
            DisplayType.BASE64 => "base64Binary",
            _ => "string"
        };

        // A custom metadata relationship to FieldDefinition names the field on the object its controlling field names.
        internal static ID FieldId(IEnumerable<string> owners, string field)
        {
            SeedEntities();
            foreach (var owner in owners)
            {
                var name = Entities.Keys.FirstOrDefault(k => SoqlCompat.Same(k, owner));
                if (name == null) continue;
                SeedFields(name);
                var id = name + "." + field;
                var row = All("FieldDefinition").FirstOrDefault(d => SoqlCompat.Same(d.GetStoredField("DurableId") as string, id));
                if (row != null) return row.Id;
            }
            return null;
        }
    }

    public static class Wide6CCompat
    {
        // Custom metadata relationships name their target (LoggingLevel__c) until they are seeded.
        internal static bool NamesMetadata(string type, string value) =>
            value.Contains('_') && type != null && type.EndsWith("__mdt", StringComparison.OrdinalIgnoreCase);

        // Custom metadata types and platform events cannot be searched.
        internal static bool Unsearchable(string name) => name != null && (name.EndsWith("__mdt", StringComparison.OrdinalIgnoreCase) || name.EndsWith("__e", StringComparison.OrdinalIgnoreCase));

        internal static Date JsonDate(string text)
        {
            try { return Date.valueOf(text); }
            catch (TypeException e) { throw new JSONException("Cannot parse \"" + text + "\": " + e.getMessage(), e); }
        }

        internal static Datetime JsonDatetime(string text)
        {
            try { return Datetime.valueOfGmt(text); }
            catch (TypeException e) { throw new JSONException("Cannot parse \"" + text + "\": " + e.getMessage(), e); }
        }

        public static T Downcast<T>(SObject record) where T : SObject => (T)record;

        // The org accepts an already prefixed attribute name such as xsi:type.
        internal static string AttributeName(string prefix, string name)
        {
            var cut = name?.IndexOf(':') ?? -1;
            if (cut <= 0 || !string.IsNullOrEmpty(prefix)) return ApexXml.Name(name, "attribute name");
            ApexXml.Name(name[..cut], "attribute name");
            ApexXml.Name(name[(cut + 1)..], "attribute name");
            return name;
        }
    }

    public partial class Schema
    {
        public static List<DescribeDataCategoryGroupResult> describeDataCategoryGroups(IEnumerable<string> sObjectNames)
        {
            foreach (var name in sObjectNames ?? throw new NullPointerException("Argument cannot be null."))
            {
                var knowledge = SoqlCompat.Same(name, "KnowledgeArticleVersion");
                if (knowledge || SoqlCompat.Same(name, "Question") || name?.EndsWith("__kav", StringComparison.OrdinalIgnoreCase) == true)
                {
                    if (!SchemaCatalog.Contains(name) && !(knowledge && SchemaCatalog.AllTypes().Any(t => t.ToString().EndsWith("__kav", StringComparison.OrdinalIgnoreCase))))
                        throw new NoAccessException("Entity: " + name + " is not api accessible");
                    continue;
                }
                throw new InvalidParameterValueException("Invalid sobject provided. The Schema.describeDataCategoryGroups() methods does not support the " + name + " sobject as a parameter. The sobject provided can not be associated with data category groups.");
            }
            return new List<DescribeDataCategoryGroupResult>();
        }

        public static List<DescribeDataCategoryGroupStructureResult> describeDataCategoryGroupStructures(IEnumerable<DataCategoryGroupSobjectTypePair> pairs, bool topCategoriesOnly) => new();
    }

    public class DataCategoryGroupSobjectTypePair
    {
        private string group, sobject;
        public string getDataCategoryGroupName() => group;
        public void setDataCategoryGroupName(string value) => group = value;
        public string getSobject() => sobject;
        public void setSobject(string value) => sobject = value;
    }

    public class DescribeDataCategoryGroupResult
    {
        public int getCategoryCount() => 0;
        public string getDescription() => null;
        public string getLabel() => null;
        public string getName() => null;
        public string getSobject() => null;
    }

    public class DescribeDataCategoryGroupStructureResult
    {
        public string getDescription() => null;
        public string getLabel() => null;
        public string getName() => null;
        public string getSobject() => null;
        public List<DataCategory> getTopCategories() => new();
    }

    public class DataCategory
    {
        public List<DataCategory> getChildCategories() => new();
        public string getLabel() => null;
        public string getName() => null;
    }

    public static partial class Site
    {
        public class ExternalUserCreateException : Exception
        {
            public ExternalUserCreateException() { }
            public ExternalUserCreateException(string message) : base(message) { }
            public List<string> getDisplayMessages() => new() { getMessage() };
        }
    }

    public static partial class Auth
    {
        public partial class AuthConfiguration
        {
            public List<Apex.SObjects.SamlSsoConfig> getSamlProviders() => new();
            public static string getAuthProviderSsoDomainUrl(string communityUrl, string startUrl, string developerName) => Url(communityUrl, startUrl, developerName, "/services/auth/sso/");
        }
    }
}

namespace Apex.System
{
    public static partial class FormulaRuntime
    {
        private static readonly global::System.Text.RegularExpressions.Regex FlowFormulaCall = new(
            @"""(?:\\.|[^""\\])*""|'(?:\\.|[^'\\])*'|/\*[\s\S]*?\*/|(?<![\w.$])(?<fn>[A-Za-z_]\w*)(?=\s*\()|(?<lhs>\bTEXT\s*\([^()]*\))\s*(?<op>==|=|!=|<>)\s*null\b",
            global::System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        private static readonly global::System.Text.RegularExpressions.Regex BareFlowReference = new(
            @"""(?:\\.|[^""\\])*""|'(?:\\.|[^'\\])*'|/\*[\s\S]*?\*/|\{![^}]+\}|(?<![\w.])(?<bare>\$Record(?:__Prior)?(?:\.\w+(?::\w+)?)+)");

        // Flow formulas also accept $Record.Field without braces.
        internal static string BraceFlowReferences(string formula) =>
            formula == null || !formula.Contains("$Record") ? formula : BareFlowReference.Replace(formula, m => m.Groups["bare"].Success ? "{!" + m.Value + "}" : m.Value);

        // Formula function names ignore case, and TEXT(x) = NULL tests for a blank value.
        private static string NormalizeFlowFormula(string formula)
        {
            if (string.IsNullOrEmpty(formula)) return formula;
            var upper = FlowFormulaCall.Replace(formula, m => m.Groups["fn"].Success ? m.Value.ToUpperInvariant() : m.Value);
            return FlowFormulaCall.Replace(upper, m => m.Groups["lhs"].Success
                ? (m.Groups["op"].Value is "!=" or "<>" ? "NOT" : "") + "(ISBLANK(" + m.Groups["lhs"].Value + "))" : m.Value);
        }
    }
}

namespace Apex.System
{
    internal static class Wide6CSoql
    {
        private const string Item = @"(?::\s*\w+|-?\d+(?:\.\d+)?)";
        private static readonly global::System.Text.RegularExpressions.Regex BindList = new(@"(?<![\w.])IN\s*\(\s*" + Item + @"(?:\s*,\s*" + Item + @")*\s*\)",
            global::System.Text.RegularExpressions.RegexOptions.IgnoreCase | global::System.Text.RegularExpressions.RegexOptions.Compiled);
        private static readonly global::System.Text.RegularExpressions.Regex BindRx = new(@":\s*(\w+)");

        // The engine reads IN (:a, :b) with numbers or dates only as literals.
        public static string InlineBindLists(string soql, Map<string, object> binds)
        {
            if (binds == null || soql.IndexOf(':') < 0 || soql.IndexOf('(') < 0) return soql;
            var edits = new List<(int, int, string)>();
            foreach (global::System.Text.RegularExpressions.Match m in BindList.Matches(DataCompatRuntime.Mask(soql)))
            {
                var found = new List<(int, int, string)>();
                foreach (global::System.Text.RegularExpressions.Match b in BindRx.Matches(m.Value))
                {
                    var literal = SoqlCompat.TryBind(binds, b.Groups[1].Value, out var v) ? Literal(ApexBoxing.Unbox(v)) : null;
                    if (literal == null) { found = null; break; }
                    found.Add((m.Index + b.Index, b.Length, literal));
                }
                if (found != null) edits.AddRange(found);
            }
            return edits.Count == 0 ? soql : SoqlCompat.Apply(soql, edits);
        }

        private static string Literal(object v)
        {
            var c = global::System.Globalization.CultureInfo.InvariantCulture;
            return v switch
            {
                int or long => Convert.ToString(v, c),
                decimal d => d.ToString("0.############################", c),
                double d when double.IsFinite(d) && global::System.Math.Abs(d) < 1e20 => ((decimal)d).ToString("0.############################", c),
                Date d => d.toDateTime().ToString("yyyy-MM-dd", c),
                Datetime t => t.toDateTime().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", c),
                _ => null
            };
        }
    }
}

namespace ConnectApi
{
    public class Community
    {
        public string id { get; set; }
        public string name { get; set; }
        public string description { get; set; }
        public string siteUrl { get; set; }
        public string loginUrl { get; set; }
        public string url { get; set; }
        public string urlPathPrefix { get; set; }
        public string status { get; set; }
        public bool? invitationsEnabled { get; set; }
        public bool? sendWelcomeEmail { get; set; }
        public bool? siteAsContainerEnabled { get; set; }
    }

    public class CommunityPage
    {
        public Apex.System.List<Community> communities { get; set; } = new();
        public int? total { get; set; } = 0;
    }

    public static class Communities
    {
        public static CommunityPage getCommunities()
        {
            if (Apex.System.Test.Running) throw new Apex.System.UnsupportedOperationException("ConnectApi methods are not supported in data siloed tests. Please use @IsTest(SeeAllData=true).");
            return new();
        }
        public static CommunityPage getCommunities(object communityStatus) => getCommunities();

        public static Community getCommunity(string communityId)
        {
            if (communityId == null || !communityId.StartsWith("0DB", StringComparison.Ordinal))
                throw new ConnectApiException("Illegal value for parameter: 'communityId': " + communityId);
            var row = Apex.System.CorpusApiRuntime.Stored(Apex.System.DataCompatRuntime.AsId(communityId))
                ?? throw new ConnectApiException("Resource not found.");
            var prefix = Convert.ToString(row.GetStoredField("UrlPathPrefix"));
            var site = "https://" + Apex.System.DomainCreator.getExperienceCloudSitesHostname() + (string.IsNullOrEmpty(prefix) ? "" : "/" + prefix);
            return new Community { id = communityId, name = Convert.ToString(row.GetStoredField("Name")), siteUrl = site, loginUrl = site + "/login", urlPathPrefix = prefix, status = "Live" };
        }
    }
}

namespace Apex.System
{
    public static partial class RecordTypeCatalog
    {
        private static readonly HashSet<string> PersonTypes = new(StringComparer.OrdinalIgnoreCase);

        internal static bool AnyPersonType => PersonTypes.Count > 0;
        internal static bool IsPerson(RecordTypeDef d) => d != null && PersonTypes.Count > 0 && d.ObjectName == "Account" && PersonTypes.Contains(d.DeveloperName);

        // Record types kept under PersonAccount belong to Account.
        private static string PersonOwner(string objectName, string developerName)
        {
            if (!string.Equals(objectName, "PersonAccount", StringComparison.OrdinalIgnoreCase)) return objectName;
            PersonTypes.Add(developerName);
            return "Account";
        }

        internal static bool MarkPersonAccount(SObject r)
        {
            if (PersonTypes.Count == 0 || r?.ApiName != "Account") return false;
            var type = r.GetStoredField("RecordTypeId")?.ToString();
            var person = type != null && IsPerson(Find("Account", type));
            r.PutInternal("IsPersonAccount", person);
            if (person && Convert.ToString(r.GetStoredField("LastName")) is { Length: > 0 })
                r.PutInternal("Name", string.Join(" ", new[] { "FirstName", "MiddleName", "LastName", "Suffix" }
                    .Select(p => Convert.ToString(r.GetStoredField(p))?.Trim()).Where(p => !string.IsNullOrEmpty(p))));
            return person;
        }
    }
}

namespace Apex.System
{
    public static partial class String
    {
        public static string join(List<ID> values, string separator) => join<ID>(values, separator);
        public static string join(Set<ID> values, string separator) => join<ID>(values, separator);
        public static string join(Iterable<ID> values, string separator) =>
            string.Join(separator, values == null ? Enumerable.Empty<string>() : ApexCovariance.Enumerate(values).Cast<object>().Select(v => v?.ToString() ?? ""));
    }
}

namespace Apex.System
{
    public static partial class FlowRuntime
    {
        private static readonly HashSet<(string, string)> RunningFlows = new();

        // An after-save flow that saves its own record does not start itself again on that record.
        private static void RunOnce(FlowDefinition flow, FlowExecution execution, SObject record)
        {
            if (flow.TriggerType != "RecordAfterSave" || record.Id == null) { execution.Run(); return; }
            var key = (flow.Name, record.Id.ToString());
            RunningFlows.Add(key);
            try { execution.Run(); }
            finally { RunningFlows.Remove(key); }
        }

        private static bool IsRunning(FlowDefinition flow, SObject record) =>
            RunningFlows.Count > 0 && record.Id != null && RunningFlows.Contains((flow.Name, record.Id.ToString()));
    }

    public static partial class RecordTypeCatalog
    {
        private static bool personImplied;

        // A validation rule on IsPersonAccount only deploys to an org with person accounts.
        internal static void ImplyPersonAccounts(bool active, string condition)
        {
            if (active && condition != null && condition.Contains("IsPersonAccount", StringComparison.OrdinalIgnoreCase)) personImplied = true;
        }

        internal static void AddImpliedPersonType()
        {
            if (personImplied && !AnyPersonType) Register("PersonAccount", "PersonAccount", "Person Account", true, null);
        }
    }
}

namespace Apex.SObjects
{
    using Apex.System;

    public class EntityParticle : SObject
    {
        public EntityParticle() : base("EntityParticle") { }
        public static Apex.System.SObjectType SObjectType => SchemaCatalog.GetType("EntityParticle");
        public static Apex.System.SObjectType getSObjectType() => SObjectType;
        public string DurableId { get => GeneratedFieldAccess.Text(get("DurableId")); set => put("DurableId", value); }
        public new string QualifiedApiName { get => GeneratedFieldAccess.Text(get("QualifiedApiName")); set => put("QualifiedApiName", value); }
        public new string DeveloperName { get => GeneratedFieldAccess.Text(get("DeveloperName")); set => put("DeveloperName", value); }
        public new string MasterLabel { get => GeneratedFieldAccess.Text(get("MasterLabel")); set => put("MasterLabel", value); }
        public string Label { get => GeneratedFieldAccess.Text(get("Label")); set => put("Label", value); }
        public string DataType { get => GeneratedFieldAccess.Text(get("DataType")); set => put("DataType", value); }
        public string ValueTypeId { get => GeneratedFieldAccess.Text(get("ValueTypeId")); set => put("ValueTypeId", value); }
        public string ExtraTypeInfo { get => GeneratedFieldAccess.Text(get("ExtraTypeInfo")); set => put("ExtraTypeInfo", value); }
        public string RelationshipName { get => GeneratedFieldAccess.Text(get("RelationshipName")); set => put("RelationshipName", value); }
        public string ReferenceTargetField { get => GeneratedFieldAccess.Text(get("ReferenceTargetField")); set => put("ReferenceTargetField", value); }
        public string InlineHelpText { get => GeneratedFieldAccess.Text(get("InlineHelpText")); set => put("InlineHelpText", value); }
        public new string NamespacePrefix { get => GeneratedFieldAccess.Text(get("NamespacePrefix")); set => put("NamespacePrefix", value); }
        public int? Length { get => GeneratedFieldAccess.Int(get("Length")); set => put("Length", value); }
        public int? Precision { get => GeneratedFieldAccess.Int(get("Precision")); set => put("Precision", value); }
        public int? Scale { get => GeneratedFieldAccess.Int(get("Scale")); set => put("Scale", value); }
        public int? Digits { get => GeneratedFieldAccess.Int(get("Digits")); set => put("Digits", value); }
        public int? ByteLength { get => GeneratedFieldAccess.Int(get("ByteLength")); set => put("ByteLength", value); }
        public bool? IsCreatable { get => GeneratedFieldAccess.Flag(get("IsCreatable")); set => put("IsCreatable", value); }
        public bool? IsUpdatable { get => GeneratedFieldAccess.Flag(get("IsUpdatable")); set => put("IsUpdatable", value); }
        public bool? IsCalculated { get => GeneratedFieldAccess.Flag(get("IsCalculated")); set => put("IsCalculated", value); }
        public bool? IsHighScaleNumber { get => GeneratedFieldAccess.Flag(get("IsHighScaleNumber")); set => put("IsHighScaleNumber", value); }
        public bool? IsHtmlFormatted { get => GeneratedFieldAccess.Flag(get("IsHtmlFormatted")); set => put("IsHtmlFormatted", value); }
        public bool? IsNameField { get => GeneratedFieldAccess.Flag(get("IsNameField")); set => put("IsNameField", value); }
        public bool? IsNillable { get => GeneratedFieldAccess.Flag(get("IsNillable")); set => put("IsNillable", value); }
        public bool? IsWorkflowFilterable { get => GeneratedFieldAccess.Flag(get("IsWorkflowFilterable")); set => put("IsWorkflowFilterable", value); }
        public bool? IsCompactLayoutable { get => GeneratedFieldAccess.Flag(get("IsCompactLayoutable")); set => put("IsCompactLayoutable", value); }
        public bool? IsUnique { get => GeneratedFieldAccess.Flag(get("IsUnique")); set => put("IsUnique", value); }
        public bool? IsAutonumber { get => GeneratedFieldAccess.Flag(get("IsAutonumber")); set => put("IsAutonumber", value); }
        public bool? IsCaseSensitive { get => GeneratedFieldAccess.Flag(get("IsCaseSensitive")); set => put("IsCaseSensitive", value); }
        public bool? IsDefaultedOnCreate { get => GeneratedFieldAccess.Flag(get("IsDefaultedOnCreate")); set => put("IsDefaultedOnCreate", value); }
        public bool? IsDependentPicklist { get => GeneratedFieldAccess.Flag(get("IsDependentPicklist")); set => put("IsDependentPicklist", value); }
        public bool? IsEncrypted { get => GeneratedFieldAccess.Flag(get("IsEncrypted")); set => put("IsEncrypted", value); }
        public bool? IsIdLookup { get => GeneratedFieldAccess.Flag(get("IsIdLookup")); set => put("IsIdLookup", value); }
        public bool? IsLayoutable { get => GeneratedFieldAccess.Flag(get("IsLayoutable")); set => put("IsLayoutable", value); }
        public bool? IsPermissionable { get => GeneratedFieldAccess.Flag(get("IsPermissionable")); set => put("IsPermissionable", value); }
        public bool? IsCompound { get => GeneratedFieldAccess.Flag(get("IsCompound")); set => put("IsCompound", value); }
        public bool? IsComponent { get => GeneratedFieldAccess.Flag(get("IsComponent")); set => put("IsComponent", value); }
        public bool? IsApiFilterable { get => GeneratedFieldAccess.Flag(get("IsApiFilterable")); set => put("IsApiFilterable", value); }
        public bool? IsApiSortable { get => GeneratedFieldAccess.Flag(get("IsApiSortable")); set => put("IsApiSortable", value); }
        public bool? IsApiGroupable { get => GeneratedFieldAccess.Flag(get("IsApiGroupable")); set => put("IsApiGroupable", value); }
        public bool? IsDisplayLocationInDecimal { get => GeneratedFieldAccess.Flag(get("IsDisplayLocationInDecimal")); set => put("IsDisplayLocationInDecimal", value); }
        public bool? IsFieldHistoryTracked { get => GeneratedFieldAccess.Flag(get("IsFieldHistoryTracked")); set => put("IsFieldHistoryTracked", value); }
        public ID EntityDefinitionId { get => GeneratedFieldAccess.Ref(get("EntityDefinitionId")); set => put("EntityDefinitionId", value); }
        public Apex.SObjects.EntityDefinition EntityDefinition { get => GeneratedFieldAccess.Parent<Apex.SObjects.EntityDefinition>(this, "EntityDefinition"); set => AssignParent("EntityDefinition", value); }
        public ID FieldDefinitionId { get => GeneratedFieldAccess.Ref(get("FieldDefinitionId")); set => put("FieldDefinitionId", value); }
        public Apex.SObjects.FieldDefinition FieldDefinition { get => GeneratedFieldAccess.Parent<Apex.SObjects.FieldDefinition>(this, "FieldDefinition"); set => AssignParent("FieldDefinition", value); }
    }

    public partial class SetupEntityAccess
    {
        public SObject SetupEntity { get => GeneratedFieldAccess.Parent<SObject>(this, "SetupEntity"); set => AssignParent("SetupEntity", value); }
    }
}
