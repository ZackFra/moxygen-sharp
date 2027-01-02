namespace Apex.ApexSharp.ApexAttributes
{
    [AttributeUsage(AttributeTargets.All, AllowMultiple = true)]
    public sealed class RestResourceAttribute : Attribute
    {
        public string urlMapping { get; set; }
    }

    [AttributeUsage(AttributeTargets.All, AllowMultiple = true)]
    public sealed class HttpGetAttribute : Attribute { }

    [AttributeUsage(AttributeTargets.All, AllowMultiple = true)]
    public sealed class HttpPostAttribute : Attribute { }

    [AttributeUsage(AttributeTargets.All, AllowMultiple = true)]
    public sealed class HttpPutAttribute : Attribute { }

    [AttributeUsage(AttributeTargets.All, AllowMultiple = true)]
    public sealed class HttpPatchAttribute : Attribute { }

    [AttributeUsage(AttributeTargets.All, AllowMultiple = true)]
    public sealed class HttpDeleteAttribute : Attribute { }
}

namespace Apex.System
{
    internal static class CalloutGuard
    {
        internal static void Check()
        {
            if (Database.HoldsSavepoint) throw new CalloutException("All active Savepoints must be released before making callouts.");
            if (Limits.HasPendingWork) throw new CalloutException("You have uncommitted work pending. Please commit or rollback before calling out");
        }
    }

    public partial class HttpRequest
    {
        public bool getCompressed() => compressed;
        public void setClientCertificateName(string clientCertDevName) { if (Wide9MCompat.Arg(clientCertDevName, 1).Length == 0) throw new CalloutException("Invalid client cert name: ''"); }
    }

    public partial class HttpResponse
    {
        public void setBodyAsBlob(Blob value)
        {
            binary = null;
            try { body = Wide9MCompat.Arg(value, 1).toString(); }
            catch (StringException)
            {
                binary = value;
                body = global::System.Text.Encoding.UTF8.GetString(value.bytes());
            }
        }
    }

    public partial class RestRequest
    {
        public string remoteAddress { get; set; }
        public string resourcePath { get; set; }
        public void addHeader(string name, string value) => Wide17CCompat.Header(headers, name, value);
        public void addParameter(string name, string value) => @params.put(name, value);
    }

    public partial class RestResponse
    {
        public void addHeader(string name, string value) => Wide17CCompat.Header(headers, name, value);
    }

    // Static resource bodies embedded at transpile time.
    public static class StaticResourceCatalog
    {
        private static readonly Dictionary<string, byte[]> Bodies = new(StringComparer.OrdinalIgnoreCase);

        public static void Register(string name, string base64) => Bodies[name] = Convert.FromBase64String(base64);

        internal static Blob Load(string name)
        {
            if (name != null && Bodies.TryGetValue(name, out var body)) return new Blob(body);
            if (name != null && name.Contains("__") && Bodies.TryGetValue(name.Substring(name.IndexOf("__", StringComparison.Ordinal) + 2), out body)) return new Blob(body);
            throw new NullPointerException("Static Resource not found: " + (name ?? "<null>"));
        }
    }

    public abstract partial class StaticResourceMockBase : HTTPCalloutMock
    {
        private readonly Dictionary<string, string> headers = new(StringComparer.OrdinalIgnoreCase);
        private string status = "OK";
        private int statusCode = 200;

        public void setHeader(string key, string value) => headers[Wide9MCompat.Arg(key, 1)] = Wide9MCompat.Arg(value, 2);
        public void setStatus(string httpStatus) => status = Wide9MCompat.Arg(httpStatus, 1);
        public void setStatusCode(int httpStatusCode) => statusCode = httpStatusCode;

        internal abstract string ResourceFor(HttpRequest request);

        public HttpResponse respond(HttpRequest request)
        {
            var response = new HttpResponse();
            response.status = status;
            response.setStatusCode(statusCode);
            foreach (var pair in headers) if (pair.Key != null && pair.Value != null) response.setHeader(pair.Key, pair.Value);
            response.setBodyAsBlob(StaticResourceCatalog.Load(ResourceFor(request)));
            return response;
        }
    }

    public class StaticResourceCalloutMock : StaticResourceMockBase
    {
        private string resource;
        public void setStaticResource(string resourceName) => resource = resourceName;
        internal override string ResourceFor(HttpRequest request) => resource;
    }

    public class MultiStaticResourceCalloutMock : StaticResourceMockBase
    {
        private readonly Dictionary<string, string> resources = new(StringComparer.Ordinal);
        public void setStaticResource(string endpoint, string resourceName) => resources[NamedCredentials.Resolve(endpoint) ?? ""] = resourceName;
        internal override string ResourceFor(HttpRequest request) =>
            resources.TryGetValue(NamedCredentials.Resolve(request?.getEndpoint()) ?? "", out var name) ? name
                : null;
    }
}
