using System.Text.RegularExpressions;

namespace Apex.System;

// Visualforce, REST, Site, Auth and Version behavior checked against a Salesforce org.
public static class Wide17CCompat
{
    internal const string DataNotAvailable =
        "The data you were trying to access could not be found. It may be due to another user deleting the data or a system error. " +
        "If you know the data is not deleted but cannot access it, please look at our <A href=\"https://help.salesforce.com/\" title=\"support (New Window)\">support</a> page.";

    internal static string Show(object value) => value is Blob b ? "Blob[" + b.bytes().Length + "]" : ApexText.Format(value);

    internal static string Record(string type, params (string Name, object Value)[] fields) =>
        type + ":[" + string.Join(", ", fields.Select(f => f.Name + "=" + Show(f.Value))) + "]";

    // ---------- ApexPages messages ----------

    internal static void AddMessages(global::System.Exception ex)
    {
        if (ex is DmlException dml && dml.Rows().Count > 0)
        {
            foreach (var (owner, error) in dml.Rows()) AddError(owner, error);
            return;
        }
        var text = ex.Message ?? "";
        ApexPages.addMessage(new ApexPages.Message(ApexPages.Severity.ERROR, text));
    }

    internal static void AddError(string owner, Database.Error error)
    {
        var code = error.getStatusCode();
        var text = error.getMessage() ?? "";
        if (code == "INVALID_CROSS_REFERENCE_KEY" && text.StartsWith("invalid cross reference id", StringComparison.OrdinalIgnoreCase))
        {
            ApexPages.addMessage(new ApexPages.Message(ApexPages.Severity.ERROR, "Data Not Available", DataNotAvailable));
            return;
        }
        if (code == "INSUFFICIENT_ACCESS_ON_CROSS_REFERENCE_ENTITY")
        {
            ApexPages.addMessage(new ApexPages.Message(ApexPages.Severity.ERROR, "Insufficient Privileges", "You do not have the level of access necessary to perform the operation you requested. Please contact the owner of the record or your administrator if access is necessary."));
            return;
        }
        if (code == "ENTITY_IS_DELETED")
        {
            ApexPages.addMessage(new ApexPages.Message(ApexPages.Severity.ERROR, "Record deleted", "The record you attempted to access has been deleted. The user who deleted this record may be able to recover it from the Recycle Bin."));
            return;
        }
        string label = null;
        var field = error.getFields().FirstOrDefault();
        if (field != null && owner != null && SchemaCatalog.Contains(owner))
        {
            label = SoqlCompat.Field(owner, field)?.getLabel();
            if (label != null && code is not ("REQUIRED_FIELD_MISSING" or "FIELD_CUSTOM_VALIDATION_EXCEPTION") && !text.StartsWith(label + ": ", StringComparison.Ordinal)) text = label + ": " + text;
        }
        ApexPages.addMessage(new ApexPages.Message(ApexPages.Severity.ERROR, text, text, label));
    }

    // ---------- PageReference and Cookie ----------

    internal static bool DefaultRedirect(string url) =>
        url == null || !(url.StartsWith("/apex/", StringComparison.OrdinalIgnoreCase) || url.StartsWith("/") && url.Split('?', '#')[0].EndsWith(".apexp", StringComparison.OrdinalIgnoreCase));

    private static readonly Dictionary<string, string> Resources = new(StringComparer.OrdinalIgnoreCase);
    private static readonly long Stamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds() * 1000;

    public static void RegisterResource(string name) => Resources[name] = name;

    internal static PageReference Resource(string name, string path)
    {
        if (!Resources.ContainsKey(Wide9MCompat.Arg(name, 1))) throw new InvalidParameterValueException("Static Resource does not exist");
        return new PageReference("/resource/" + Stamp + "/" + name + (path == null ? "" : "/" + path));
    }

    internal static string SameSite(string value)
    {
        if (value is null or "None" or "Lax" or "Strict") return value;
        throw new InvalidParameterValueException("Invalid SameSite value \"" + value + "\". Expected one of: None, Lax, or Secure.");
    }

    internal static List<SelectOption> ListViews(string owner)
    {
        var options = new List<SelectOption>();
        SetupMetadata.Prepare("SELECT Id FROM ListView");
        foreach (var row in CorpusApiRuntime.All("ListView"))
        {
            if (!string.Equals(row.GetStoredField("SobjectType")?.ToString(), owner, StringComparison.OrdinalIgnoreCase)) continue;
            options.add(new SelectOption(row.Id.ToString(), row.GetStoredField("Name")?.ToString()));
        }
        if (options.Count == 0 && owner != null)
        {
            var n = owner.Aggregate(17L, (h, c) => (h * 31 + char.ToLowerInvariant(c)) % 100000000);
            options.add(new SelectOption(ID.valueOf("00BDEF" + n.ToString("000000000")).ToString(), "All"));
        }
        return options;
    }

    // ---------- REST ----------

    private static readonly HashSet<string> Reserved = new(StringComparer.OrdinalIgnoreCase) { "Content-Length", "Set-Cookie", "Set-Cookie2", "Cookie", "Authorization" };

    internal static void Header(Map<string, string> headers, string name, string value)
    {
        if (name == null || Reserved.Contains(name)) throw new InvalidHeaderException("Header name \"" + (name ?? "null") + "\" is not allowed.");
        headers.put(name, value);
    }

    // ---------- Auth ----------

    internal static string SsoUrl(string communityUrl, string startUrl, string developerName)
    {
        var query = new global::System.Collections.Generic.List<string>();
        string url;
        if (string.IsNullOrEmpty(communityUrl)) url = Url.getOrgDomainUrl().toExternalForm() + "/services/auth/sso/" + developerName;
        else
        {
            url = "https://login.salesforce.com/services/auth/sso/" + UserInfo.getOrganizationId() + "/" + developerName;
            query.Add("community=" + UrlCodec.Encode(communityUrl, "UTF-8"));
        }
        if (!string.IsNullOrEmpty(startUrl)) query.Add("startURL=" + UrlCodec.Encode(startUrl, "UTF-8"));
        return query.Count == 0 ? url : url + "?" + string.Join("&", query);
    }

    internal static int VersionPart(int value, string part) =>
        value >= 0 ? value : throw new InvalidParameterValueException(part + " number is null or out of range (>= 0)");
}

public class InvalidHeaderException : Exception
{
    public InvalidHeaderException() { }
    public InvalidHeaderException(string message) : base(message) { }
    public InvalidHeaderException(global::System.Exception inner) : base(inner) { }
    public InvalidHeaderException(string message, global::System.Exception inner) : base(message, inner) { }
}

public class RequiredFeatureMissingException : Exception
{
    public RequiredFeatureMissingException() { }
    public RequiredFeatureMissingException(string message) : base(message) { }
    public RequiredFeatureMissingException(global::System.Exception inner) : base(inner) { }
    public RequiredFeatureMissingException(string message, global::System.Exception inner) : base(message, inner) { }
}

public partial class DmlException
{
    internal global::System.Collections.Generic.List<(string Owner, Database.Error Error)> Rows() =>
        dmlErrors.Select(e => (
            e.Index >= 0 && rowTypes != null && e.Index < rowTypes.Length && rowTypes[e.Index] != null ? rowTypes[e.Index]
            : string.IsNullOrEmpty(e.Id) ? null : SchemaCatalog.TypeFromId(ID.valueOf(e.Id))?.ToString(),
            e.Error)).ToList();
}

public static partial class ApexPages
{
    public partial class StandardSetController
    {
        private string filterId;
        public List<SelectOption> getListViewOptions() => Wide17CCompat.ListViews(apiName);
        public string getFilterId() => filterId ?? getListViewOptions().FirstOrDefault()?.getValue();
        private void Unmodified()
        {
            if (records.Any(row => row != null && IsChanged(row))) throw new VisualforceException("Modified rows exist in the records collection!");
        }

        public void setFilterId(string filterId) => this.filterId = filterId is { Length: 15 } ? ID.valueOf(filterId).ToString() : filterId;
    }
}

public partial class PageReference
{
    public static PageReference forResource(string resourceName) => Wide17CCompat.Resource(resourceName, null);
    public static PageReference forResource(string resourceName, string path) => Wide17CCompat.Resource(resourceName, path);
}

public partial class Cookie
{
    public override string ToString() =>
        "System.Cookie[" + name + "=" + (value ?? "null") + ";path=" + path + ";expires=" + maxAge + ";isSecure=" + (secure ? "true" : "false") + ";isHttpOnly=" + (httpOnly ? "true" : "false") + "]";
}

public partial class RestRequest
{
    public override string ToString() => Wide17CCompat.Record("RestRequest", ("headers", headers), ("httpMethod", httpMethod), ("params", @params),
        ("remoteAddress", remoteAddress), ("requestBody", requestBody), ("requestURI", requestURI), ("resourcePath", resourcePath));
}

public partial class RestResponse
{
    public override string ToString() => Wide17CCompat.Record("RestResponse", ("headers", headers), ("responseBody", responseBody), ("statusCode", statusCode));
}

public static partial class Site
{
    public static string getAnalyticsTrackingCode() => null;
    public static void setPortalUserAsAuthProvider(SObject user, string contactId) { }
}

public partial class Version
{
    public bool equals(object other) => Equals(other);
    public int hashCode() => GetHashCode();
    public override bool Equals(object obj) => obj is Version v && v.majorValue == majorValue && v.compareTo(this) == 0;
    public override int GetHashCode() => HashCode.Combine(majorValue, minorValue, patchValue);
    public static bool operator ==(Version a, Version b) => Equals(a, b);
    public static bool operator !=(Version a, Version b) => !Equals(a, b);
}

public static partial class Auth
{
    public partial class VerificationResult
    {
        public override string ToString() => Wide17CCompat.Record("VerificationResult", ("message", message), ("redirect", redirect), ("success", success));
    }

    public partial class UserData
    {
        public string idTokenJSONString { get; set; }
        public override string ToString() => Wide17CCompat.Record("UserData", ("attributeMap", attributeMap), ("email", email), ("firstName", firstName),
            ("fullName", fullName), ("idToken", idToken), ("idTokenJSONString", idTokenJSONString), ("identifier", identifier), ("lastName", lastName),
            ("link", link), ("locale", locale), ("provider", provider), ("siteLoginUrl", siteLoginUrl), ("userInfoJSONString", userInfoJSONString), ("username", username));
    }

    public partial class AuthProviderCallbackState
    {
        public override string ToString() => Wide17CCompat.Record("AuthProviderCallbackState", ("body", body), ("headers", headers), ("queryParameters", queryParameters));
    }

    public partial class AuthProviderTokenResponse
    {
        public override string ToString() => Wide17CCompat.Record("AuthProviderTokenResponse", ("idToken", idToken), ("oauthSecretOrRefreshToken", oauthSecretOrRefreshToken),
            ("oauthToken", oauthToken), ("provider", provider), ("state", state));
    }

    public partial class OAuthRefreshResult
    {
        public override string ToString() => Wide17CCompat.Record("OAuthRefreshResult", ("accessToken", accessToken), ("error", error), ("refreshToken", refreshToken));
    }
}
