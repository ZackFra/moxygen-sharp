using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Xml;

namespace Apex.System;

public interface Callable
{
    object call(string action, Map<string, object> args);
}

public partial class SelectOption
{
    private string value;
    private string label;
    private bool disabled;
    private bool escapeItem = true;
    public SelectOption(string value, string label) : this(value, label, false) { }
    public SelectOption(string value, string label, bool disabled)
    {
        this.value = value ?? throw new NullPointerException("Argument 1 cannot be null");
        this.label = label ?? throw new NullPointerException("Argument 2 cannot be null");
        this.disabled = disabled;
    }
    public void setValue(string value) => this.value = value ?? throw new NullPointerException("Argument 1 cannot be null");
    public void setLabel(string label) => this.label = label ?? throw new NullPointerException("Argument 1 cannot be null");
    public bool getEscapeItem() => escapeItem;
    public void setEscapeItem(bool escape) => escapeItem = escape;
    public override string ToString() => $"System.SelectOption[value=\"{value}\", label=\"{label}\", disabled=\"{(disabled ? "true" : "false")}\"]";
    public string getValue() => value;
    public string getLabel() => label;
    public bool getDisabled() => disabled;
    public void setDisabled(bool value) => disabled = value;
}

public enum RoundingMode
{
    UP, DOWN, CEILING, FLOOR, HALF_UP, HALF_DOWN, HALF_EVEN, UNNECESSARY
}

public enum AccessType
{
    CREATABLE, READABLE, UPDATABLE, UPSERTABLE
}

public static class CustomMetadataStore
{
    private static readonly List<SObject> Rows = new();

    public static void Register(SObject row)
    {
        if (row != null)
        {
            if (ProjectNamespace.Prefix != null) row.put("NamespacePrefix", ProjectNamespace.Prefix);
            Rows.Add(row);
        }
    }

    public static void Seed()
    {
        if (LocalDatabase.InsertHandler == null || Rows.Count == 0)
        {
            return;
        }

        var copies = new List<SObject>();
        var links = new List<(SObject Row, string Field, string Target, string Name)>();
        foreach (var row in Rows)
        {
            var copy = SchemaCatalog.NewSObject(row.ApiName);
            foreach (var field in row.getPopulatedFieldsAsMap())
            {
                // Metadata relationships name their target in the source files.
                if (field.Value is string name && field.Key.EndsWith("__c", StringComparison.OrdinalIgnoreCase) &&
                    SoqlCompat.Field(row.ApiName, field.Key) is { } describe && describe.getType() == DisplayType.REFERENCE && describe.getReferenceTo().Count > 0)
                {
                    links.Add((copy, field.Key, describe.getReferenceTo()[0].ToString(), name));
                    continue;
                }

                copy.put(field.Key, field.Value);
            }

            Wide11CCompat.FillMetadataDefaults(copy);
            Wide16CSettings.SeedMetadata(copy);
            copies.add(copy);
        }

        LocalDatabase.InsertHandler(copies, true);
        foreach (var (row, field, target, name) in links)
        {
            var id = SoqlCompat.Same(target, "EntityDefinition")
                ? CorpusApiRuntime.EntityId(name)
                : SoqlCompat.Same(target, "FieldDefinition")
                ? CorpusApiRuntime.FieldId(links.Where(l => l.Row == row && SoqlCompat.Same(l.Target, "EntityDefinition")).Select(l => l.Name), name)
                : copies.FirstOrDefault(c => SoqlCompat.Same(c.ApiName, target) && SoqlCompat.Same(c.get("DeveloperName") as string, name))?.Id;
            if (id == null || row.Id == null) continue;
            LocalDatabase.GetById(row.Id)?.put(field, id);
        }
    }

    public static void ClearRegistrations() => Rows.Clear();
}

public static partial class StaticDataLoader
{
    public static List<SObject> Load(SObjectType type, string resourceName)
    {
        var rows = new List<SObject>();
        if (type == null) throw new NullPointerException("sObject type token cannot be null");
        if (resourceName == null) throw new NullPointerException("staticResourceName cannot be null");

        var lines = Lines(resourceName).Where(line => !string.IsNullOrWhiteSpace(line)).ToList();
        if (lines.Count < 2) throw new StringException("Static Resource has no content: " + resourceName);

        var headers = SplitCsv(lines[0]);
        var keys = new List<string>();
        var links = new List<(SObject Row, string Field, string Key)>();
        var owner = type.ToString();
        CheckHeaders(owner, headers);
        for (var i = 1; i < lines.Count; i++)
        {
            var values = SplitCsv(lines[i]);
            var record = type.newSObject();
            string key = null;
            for (var column = 0; column < headers.Count && column < values.Count; column++)
            {
                var header = headers[column].Trim();
                var text = values[column].Trim();
                CheckCalculated(owner, resourceName, i + 1, header, text);
                if (text.Length > 0 && string.Equals(header, "Id", StringComparison.OrdinalIgnoreCase)) { key = text; continue; }
                if (text.Length > 0 && SoqlCompat.Field(owner, header) is { } field && field.getType() == DisplayType.REFERENCE)
                {
                    var known = field.getReferenceTo().Select(t => Loaded(t.ToString(), text)).FirstOrDefault(x => x != null);
                    if (known != null) { record.put(field.getName(), known); continue; }
                    if (text.Length is not (15 or 18))
                    {
                        if (field.getReferenceTo().Any(t => t.ToString() == owner)) links.Add((record, field.getName(), text));
                        continue;
                    }
                }
                Put(record, type, headers[column], values[column]);
            }

            keys.Add(key);
            rows.add(record);
        }

        if (rows.size() > 0)
        {
            Insert(rows);
        }

        for (var i = 0; i < rows.Count; i++) if (keys[i] != null && rows[i].Id != null) Keys[owner + ":" + keys[i]] = rows[i].Id;
        var relinked = new List<SObject>();
        foreach (var (row, field, key) in links)
            if (Loaded(owner, key) is { } target) { row.put(field, target); if (!relinked.Contains(row)) relinked.Add(row); }
        if (relinked.Count > 0) StandardRecordDefaults.Lenient(() => Database.update(relinked));

        FillStored(rows);
        return rows;
    }

    private static string FindCsv(string resourceName)
    {
        var names = new[] { resourceName, resourceName + ".csv" };
        foreach (var start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
        {
            var current = new DirectoryInfo(start);
            while (current != null)
            {
                foreach (var folder in StaticResourceFolders(current.FullName))
                {
                    foreach (var name in names)
                    {
                        var candidate = Path.Combine(folder, name);
                        if (File.Exists(candidate))
                        {
                            return candidate;
                        }
                    }
                }

                current = current.Parent;
            }
        }

        return null;
    }

    private static IEnumerable<string> StaticResourceFolders(string root)
    {
        var direct = Path.Combine(root, "staticresources");
        if (Directory.Exists(direct))
        {
            yield return direct;
        }

        var apex = Path.Combine(root, "apex");
        if (!Directory.Exists(apex))
        {
            yield break;
        }

        string[] children;
        try
        {
            children = Directory.GetDirectories(apex);
        }
        catch (global::System.Exception ex) when (ex is global::System.IO.IOException or UnauthorizedAccessException)
        {
            yield break;
        }

        foreach (var child in children)
        {
            var nested = Path.Combine(child, "staticresources");
            if (Directory.Exists(nested))
            {
                yield return nested;
            }
        }
    }

    private static List<string> SplitCsv(string line)
    {
        var values = new List<string>();
        var current = new global::System.Text.StringBuilder();
        var quoted = false;
        for (var i = 0; i < line.Length; i++)
        {
            var ch = line[i];
            if (ch == '"')
            {
                if (quoted && i + 1 < line.Length && line[i + 1] == '"')
                {
                    current.Append('"');
                    i++;
                }
                else
                {
                    quoted = !quoted;
                }
            }
            else if (ch == ',' && !quoted)
            {
                values.add(current.ToString());
                current.Clear();
            }
            else
            {
                current.Append(ch);
            }
        }

        values.add(current.ToString());
        return values;
    }
}

public static partial class Site
{
    public static string getName() => null;
    public static string getDomain() => null;
    public static bool isLoginEnabled() => false;
}

public partial class RestRequest
{
    public string requestURI { get; set; }
    public string httpMethod { get; set; }
    public Blob requestBody { get; set; }
    public Map<string, string> @params { get; } = new();
    public Map<string, string> headers { get; } = new();
}

public partial class RestResponse
{
    public int? statusCode { get; set; }
    public Blob responseBody { get; set; }
    public Map<string, string> headers { get; } = new();
}

public static class RestContext
{
    public static RestRequest request { get; set; }
    public static RestResponse response { get; set; }
}

public static partial class Network
{
    public static ID getNetworkId() => null;
    public static PageReference communitiesLanding() => null;
}

public static partial class FeatureManagement
{
    public static bool checkPermission(string name) => CustomPermissionRuntime.Has(name);
    public static int checkPackageIntegerValue(string name) => IntValue(name);
}

public static partial class Auth
{
    public static partial class AuthToken
    {
        public static string getAccessToken(string authProviderId, string providerName) => "local-token";
    }
}

public interface StubProvider
{
    object handleMethodCall(object stubbedObject, string stubbedMethodName, Type returnType, List<Type> listOfParamTypes, List<string> listOfParamNames, List<object> listOfArgs);
}

public static class StubFactory
{
    public static object Create(global::System.Type type, StubProvider provider)
    {
        Wide15CCompat.CheckStub(type, provider);
        if (type.IsInterface)
        {
            var proxy = DispatchProxy.Create(type, typeof(StubDispatchProxy));
            ((StubDispatchProxy)proxy).Provider = provider;
            ((StubDispatchProxy)proxy).StubType = type;
            return proxy;
        }

        return ClassStubs.Create(type, provider);
    }
}

public class StubDispatchProxy : DispatchProxy
{
    // An interface that declares toString routes implicit conversions to the provider too.
    public override string ToString()
    {
        var declared = Provider == null ? null : StubType?.GetInterfaces().Prepend(StubType).Select(i => i.GetMethod("toString", global::System.Type.EmptyTypes)).FirstOrDefault(x => x?.ReturnType == typeof(string));
        return declared == null ? (Provider == null ? base.ToString() : StubType.Name + "__sfdc_ApexStub:[stubProvider=" + Wide5AObject.Text(Provider) + "]") : (string)Invoke(declared, global::System.Array.Empty<object>());
    }

    public StubProvider Provider { get; set; }
    public global::System.Type StubType { get; set; }

    protected override object Invoke(global::System.Reflection.MethodInfo targetMethod, object[] args)
    {
        if (Provider == null) return targetMethod.ReturnType.IsValueType ? Activator.CreateInstance(targetMethod.ReturnType) : null;
        var paramTypes = new List<Type>();
        var paramNames = new List<string>();
        var paramValues = new List<object>();
        foreach (var parameter in targetMethod.GetParameters())
        {
            paramTypes.add(ClassStubs.Describe(parameter.ParameterType));
            paramNames.add("unnamed__" + parameter.Position);
        }

        if (args != null)
        {
            foreach (var arg in args) paramValues.add(arg);
        }

        var result = Provider.handleMethodCall(this, targetMethod.Name, ClassStubs.Describe(targetMethod.ReturnType), paramTypes, paramNames, paramValues);
        return Wide15CCompat.StubResult(result, targetMethod.ReturnType);
    }
}

public class Continuation
{
    public int timeout { get; set; }
    public string continuationMethod { get; set; }
    public object state { get; set; }
    public Continuation(int timeout) { this.timeout = timeout; }
    internal static readonly Dictionary<string, HttpResponse> Responses = new();
    private readonly Map<string, HttpRequest> requests = new();
    public string addHttpRequest(HttpRequest request)
    {
        if (request == null) throw new NullPointerException("Argument cannot be null.");
        var label = "Continuation-" + (++issued);
        requests.put(label, request);
        return label;
    }
    private static int issued;
    internal static void ResetLabels() { issued = 0; Responses.Clear(); }
    public override string ToString() => "Continuation:[ContinuationMethod: " + (continuationMethod ?? "null") + ", Timeout: " + timeout + "]";
    public Map<string, HttpRequest> getRequests() => requests.clone();
    public static HttpResponse getResponse(string label) => label != null && Responses.TryGetValue(label, out var r) ? r : null;
}

public static class LabelCatalog
{
    private static readonly Map<string, string> Values = new();
    public static void put(string name, string value) => Values.put(name, value);
    public static string get(string name) => Values.containsKey(name) ? Values.get(name) : name;
    public static void clear() => Values.clear();
}
