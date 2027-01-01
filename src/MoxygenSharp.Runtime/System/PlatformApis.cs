using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Xml;

namespace Apex.System;

public interface Callable
{
    object call(string action, Map<string, object> args);
}

public class SelectOption
{
    private readonly string value;
    private readonly string label;
    private bool disabled;
    public SelectOption(string value, string label) { this.value = value; this.label = label; }
    public SelectOption(string value, string label, bool disabled) { this.value = value; this.label = label; this.disabled = disabled; }
    public string getValue() => value;
    public string getLabel() => label;
    public bool getDisabled() => disabled;
    public void setDisabled(bool value) => disabled = value;
}

public enum RoundingMode
{
    CEILING, DOWN, FLOOR, HALF_DOWN, HALF_EVEN, HALF_UP, UNNECESSARY, UP
}

public enum AccessType
{
    CREATABLE, READABLE, UPDATABLE, UPSERTABLE
}

public class UUID
{
    private readonly string value;
    private UUID(string value) { this.value = value; }
    public static UUID randomUUID() => new(Guid.NewGuid().ToString());
    public static UUID fromString(string value) => new(value);
    public override string ToString() => value;
    public string toString() => value;
}

public class Url
{
    private readonly Uri uri;
    public Url(string spec) { uri = new Uri(spec ?? "https://localhost", UriKind.RelativeOrAbsolute); }
    public Url(string protocol, string host, string file) { uri = new Uri(protocol + "://" + host + file); }
    public Url(string protocol, string host, int port, string file) { uri = new Uri(protocol + "://" + host + ":" + port + file); }
    public static Url getOrgDomainUrl() => new("https://moxygen-sharp.local");
    public static Url getSalesforceBaseUrl() => getOrgDomainUrl();
    public string getHost() => uri.IsAbsoluteUri ? uri.Host : string.Empty;
    public string getPath() => uri.IsAbsoluteUri ? uri.AbsolutePath : uri.OriginalString;
    public string getProtocol() => uri.IsAbsoluteUri ? uri.Scheme : string.Empty;
    public string getFile() => getPath();
    public int getPort() => uri.IsAbsoluteUri ? uri.Port : -1;
    public string toExternalForm() => uri.IsAbsoluteUri ? uri.AbsoluteUri : uri.OriginalString;
    public override string ToString() => toExternalForm();
}

public static class EventBus
{
    public static Database.SaveResult publish(SObject eventRecord) => publish(new List<SObject> { eventRecord }).get(0);
    public static List<Database.SaveResult> publish(List<SObject> eventRecords) => Database.insert(eventRecords ?? new List<SObject>());
}

public class SObjectAccessDecision
{
    private readonly List<SObject> records;
    public SObjectAccessDecision(List<SObject> records) { this.records = records ?? new List<SObject>(); }
    public List<SObject> getRecords() => records;
    public Map<string, Set<string>> getRemovedFields() => new();
    public Set<string> getModifiedIndexes() => new();
}

public static class Security
{
    public static SObjectAccessDecision stripInaccessible(AccessType accessType, List<SObject> records) => stripInaccessible(accessType, records, true);
    public static SObjectAccessDecision stripInaccessible(AccessType accessType, List<SObject> records, bool enforceRootObjectCRUD)
    {
        return new SObjectAccessDecision(records);
    }
}

public class Request
{
    private static readonly Request Current = new();
    public static Request getCurrent() => Current;
    public string getRequestId() => "local-request";
    public Quiddity getQuiddity() => Quiddity.SYNCHRONOUS;
}

public enum Quiddity
{
    SYNCHRONOUS, FUTURE, QUEUEABLE, BATCH_APEX, SCHEDULED, RUNTEST_SYNC, RUNTEST_ASYNC
}

public static class Cache
{
    public static OrgPartition Org { get; } = new();
    public static SessionPartition Session { get; } = new();

    public class OrgPartition
    {
        private readonly Map<string, object> values = new();
        public void put(string key, object value) => values.put(key, value);
        public object get(string key) => values.get(key);
        public bool contains(string key) => values.containsKey(key);
        public bool remove(string key) => values.remove(key) != null || values.containsKey(key) == false;
    }

    public class SessionPartition
    {
        private readonly Map<string, object> values = new();
        public void put(string key, object value) => values.put(key, value);
        public object get(string key) => values.get(key);
        public bool contains(string key) => values.containsKey(key);
    }
}

public static class CustomMetadataStore
{
    private static readonly List<SObject> Rows = new();

    public static void Register(SObject row)
    {
        if (row != null)
        {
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
        foreach (var row in Rows)
        {
            var copy = SchemaCatalog.NewSObject(row.ApiName);
            foreach (var field in row.getPopulatedFieldsAsMap())
            {
                copy.put(field.Key, field.Value);
            }

            copies.add(copy);
        }

        LocalDatabase.InsertHandler(copies, true);
    }

    public static void ClearRegistrations() => Rows.Clear();
}

public static class StaticDataLoader
{
    public static List<SObject> Load(SObjectType type, string resourceName)
    {
        var rows = new List<SObject>();
        var path = FindCsv(resourceName);
        if (type == null || path == null)
        {
            return rows;
        }

        var lines = File.ReadAllLines(path).Where(line => !string.IsNullOrWhiteSpace(line)).ToList();
        if (lines.Count < 2)
        {
            return rows;
        }

        var headers = SplitCsv(lines[0]);
        for (var i = 1; i < lines.Count; i++)
        {
            var values = SplitCsv(lines[i]);
            var record = type.newSObject();
            for (var column = 0; column < headers.Count && column < values.Count; column++)
            {
                record.put(headers[column], values[column]);
            }

            rows.add(record);
        }

        if (rows.size() > 0)
        {
            Database.insert(rows);
        }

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

public static class Approval
{
    public class ProcessSubmitRequest
    {
        private ID objectId;
        public void setObjectId(ID value) => objectId = value;
        public ID getObjectId() => objectId;
        public void setComments(string comments) { }
        public void setSubmitterId(ID submitter) { }
    }

    public class ProcessResult
    {
        public bool isSuccess() => true;
        public ID getInstanceId() => ID.valueOf("04g000000000001");
        public List<ID> getNewWorkitemIds() => new();
    }

    public static ProcessResult process(ProcessSubmitRequest request) => new();
}

public static class BusinessHours
{
    public static bool isWithin(ID businessHoursId, Datetime target) => true;
    public static ID defaultHours() => ID.valueOf("01m000000000001");
}

public static class Site
{
    public static string getName() => "local";
    public static string getDomain() => "moxygen-sharp.local";
    public static bool isLoginEnabled() => false;
}

public class RestRequest
{
    public string requestURI { get; set; }
    public string httpMethod { get; set; }
    public Blob requestBody { get; set; }
    public Map<string, string> @params { get; } = new();
    public Map<string, string> headers { get; } = new();
}

public class RestResponse
{
    public int statusCode { get; set; }
    public Blob responseBody { get; set; }
    public Map<string, string> headers { get; } = new();
}

public static class RestContext
{
    public static RestRequest request { get; set; }
    public static RestResponse response { get; set; }
}

public static class Network
{
    public static ID getNetworkId() => null;
}

public static class FeatureManagement
{
    public static bool checkPermission(string name) => true;
    public static int checkPackageIntegerValue(string name) => 0;
}

public static class Auth
{
    public static class AuthToken
    {
        public static string getAccessToken(string authProviderId, string providerName) => "local-token";
    }
}

public static class Flow
{
    public class Interview
    {
        private readonly Map<string, object> values;
        public Interview(Map<string, object> values) { this.values = values ?? new Map<string, object>(); }
        public static Interview createInterview(string name, Map<string, object> inputs) => new(inputs);
        public void start() { }
        public object getVariableValue(string name) => values.get(name);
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
        if (type == null) return null;
        if (type.IsInterface)
        {
            var proxy = DispatchProxy.Create(type, typeof(StubDispatchProxy));
            ((StubDispatchProxy)proxy).Provider = provider;
            ((StubDispatchProxy)proxy).StubType = type;
            return proxy;
        }

        return Activator.CreateInstance(type);
    }
}

public class StubDispatchProxy : DispatchProxy
{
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
            paramTypes.add(parameter.ParameterType);
            paramNames.add(parameter.Name);
        }

        if (args != null)
        {
            foreach (var arg in args) paramValues.add(arg);
        }

        return Provider.handleMethodCall(this, targetMethod.Name, targetMethod.ReturnType, paramTypes, paramNames, paramValues);
    }
}

public class Continuation
{
    public int timeout { get; set; }
    public string continuationMethod { get; set; }
    public object state { get; set; }
    public Continuation(int timeout) { this.timeout = timeout; }
    public string addHttpRequest(HttpRequest request) => "callout-1";
    public HttpResponse getResponse(string label) => new();
}

public static class Dom
{
    public class Document
    {
        private XmlElement root;
        public void load(string xml)
        {
            var document = new global::System.Xml.XmlDocument();
            document.LoadXml(xml ?? "<root />");
            root = new XmlElement(document.DocumentElement);
        }

        public XmlElement getRootElement() => root;
    }

    public class XmlElement
    {
        private readonly global::System.Xml.XmlElement element;
        public XmlElement(global::System.Xml.XmlElement element) { this.element = element; }
        public string getName() => element?.Name;
        public string getText() => element?.InnerText;
        public XmlElement getChildElement(string name, string ns)
        {
            var child = element?[name];
            return child == null ? null : new XmlElement(child);
        }
    }
}

public static class LabelCatalog
{
    private static readonly Map<string, string> Values = new();
    public static void put(string name, string value) => Values.put(name, value);
    public static string get(string name) => Values.containsKey(name) ? Values.get(name) : name;
    public static void clear() => Values.clear();
}
