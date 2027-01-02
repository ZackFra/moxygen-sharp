using Apex.System;

namespace ConnectApi;

public enum CredentialAuthenticationProtocol
{
    AwsSv4, Basic, Custom, Jwt, OAuth
}

public enum CredentialAuthenticationProtocolVariant
{
    AwsSv4_STS, ClientCredentialsClientSecret, ClientCredentialsClientSecretBasic, ClientCredentialsJwtAssertion, JwtBearer, NoAuthentication, RolesAnywhere
}

public enum CredentialAuthenticationStatus
{
    Configured, NotConfigured, Unknown
}

public enum CredentialPrincipalType
{
    AwsStsPrincipal, NamedPrincipal, PerUserPrincipal
}

public enum NamedCredentialType
{
    PrivateEndpoint, SecuredEndpoint, Standard
}

public enum CreateCredentialAction
{
    Refresh
}

public enum ExternalCredentialParameterType
{
    AuthHeader, AuthParameter, AuthProtocolVariant, AuthProvider, AuthProviderUrl, AuthProviderUrlQueryParameter, JwtBodyClaim, JwtHeaderClaim, SigningCertificate
}

public enum NamedCredentialParameterType
{
    AllowedManagedPackageNamespaces, ClientCertificate, HttpHeader, ManagedByNamespace
}

public class CredentialCustomHeaderInput
{
    public string headerName { get; set; }
    public string headerValue { get; set; }
    public string id { get; set; }
    public string ID { get => id; set => id = value; }
    public int sequenceNumber { get; set; }
}

public class CredentialCustomHeader
{
    public string headerName { get; set; }
    public string headerValue { get; set; }
    public string id { get; set; }
    public string ID { get => id; set => id = value; }
    public int sequenceNumber { get; set; }
}

public class ExternalCredentialParameterInput
{
    public string parameterDescription { get; set; }
    public string parameterName { get; set; }
    public ExternalCredentialParameterType parameterType { get; set; }
    public string parameterValue { get; set; }
}

public class ExternalCredentialParameter
{
    public string parameterDescription { get; set; }
    public string parameterName { get; set; }
    public ExternalCredentialParameterType parameterType { get; set; }
    public string parameterValue { get; set; }
}

public class NamedCredentialParameterInput
{
    public string parameterName { get; set; }
    public NamedCredentialParameterType parameterType { get; set; }
    public string parameterValue { get; set; }
}

public class NamedCredentialParameter
{
    public string parameterName { get; set; }
    public NamedCredentialParameterType parameterType { get; set; }
    public string parameterValue { get; set; }
}

public class ExternalCredentialPrincipalAccess
{
    public string developerName { get; set; }
    public string id { get; set; }
    public string ID { get => id; set => id = value; }
    public string principalType { get; set; }
    public string type { get; set; }
}

public class ExternalCredentialPrincipalInput
{
    public string principalName { get; set; }
    public CredentialPrincipalType principalType { get; set; }
    public int sequenceNumber { get; set; }
    public Apex.System.List<ExternalCredentialParameterInput> parameters { get; set; }
}

public class ExternalCredentialPrincipal
{
    public string principalName { get; set; }
    public CredentialPrincipalType principalType { get; set; }
    public int sequenceNumber { get; set; }
    public CredentialAuthenticationStatus authenticationStatus { get; set; }
    public string id { get; set; }
    public string ID { get => id; set => id = value; }
    public Apex.System.List<ExternalCredentialParameter> parameters { get; set; }
    public Apex.System.List<ExternalCredentialPrincipalAccess> principalAccess { get; set; }
}

public class ExternalCredentialInput
{
    public CredentialAuthenticationProtocol authenticationProtocol { get; set; }
    public CredentialAuthenticationProtocolVariant authenticationProtocolVariant { get; set; }
    public string developerName { get; set; }
    public string masterLabel { get; set; }
    public Apex.System.List<CredentialCustomHeaderInput> customHeaders { get; set; }
    public Apex.System.List<ExternalCredentialParameterInput> parameters { get; set; }
    public Apex.System.List<ExternalCredentialPrincipalInput> principals { get; set; }
}

public class ExternalCredential
{
    public CredentialAuthenticationProtocol authenticationProtocol { get; set; }
    public CredentialAuthenticationProtocolVariant authenticationProtocolVariant { get; set; }
    public string developerName { get; set; }
    public string masterLabel { get; set; }
    public CredentialAuthenticationStatus authenticationStatus { get; set; }
    public Apex.System.List<CredentialCustomHeader> customHeaders { get; set; }
    public string id { get; set; }
    public string ID { get => id; set => id = value; }
    public Apex.System.List<ExternalCredentialParameter> parameters { get; set; }
    public Apex.System.List<ExternalCredentialPrincipal> principals { get; set; }
    public Apex.System.List<NamedCredential> relatedNamedCredentials { get; set; }
    public string url { get; set; }
}

public class ExternalCredentialList
{
    public Apex.System.List<ExternalCredential> externalCredentials { get; set; }
}

public class NamedCredentialCalloutOptionsInput
{
    public bool allowMergeFieldsInBody { get; set; }
    public bool allowMergeFieldsInHeader { get; set; }
    public bool generateAuthorizationHeader { get; set; }
}

public class NamedCredentialCalloutOptions
{
    public bool allowMergeFieldsInBody { get; set; }
    public bool allowMergeFieldsInHeader { get; set; }
    public bool generateAuthorizationHeader { get; set; }
}

public class NamedCredentialInput
{
    public string calloutUrl { get; set; }
    public string description { get; set; }
    public string developerName { get; set; }
    public string masterLabel { get; set; }
    public NamedCredentialType type { get; set; }
    public NamedCredentialCalloutOptionsInput calloutOptions { get; set; }
    public Apex.System.List<CredentialCustomHeaderInput> customHeaders { get; set; }
    public Apex.System.List<ExternalCredentialInput> externalCredentials { get; set; }
    public Apex.System.List<NamedCredentialParameterInput> parameters { get; set; }
}

public partial class NamedCredential
{
    public string calloutUrl { get; set; }
    public string description { get; set; }
    public string developerName { get; set; }
    public string masterLabel { get; set; }
    public NamedCredentialType type { get; set; }
    public CredentialAuthenticationStatus authenticationStatus { get; set; }
    public NamedCredentialCalloutOptions calloutOptions { get; set; }
    public Apex.System.List<CredentialCustomHeader> customHeaders { get; set; }
    public Apex.System.List<ExternalCredential> externalCredentials { get; set; }
    public string id { get; set; }
    public string ID { get => id; set => id = value; }
    public Apex.System.List<NamedCredentialParameter> parameters { get; set; }
    public string url { get; set; }
}

public class NamedCredentialList
{
    public Apex.System.List<NamedCredential> namedCredentials { get; set; }
}

public class CredentialValueInput
{
    public bool encrypted { get; set; }
    public int revision { get; set; }
    public string value { get; set; }
}

public class CredentialValue
{
    public bool encrypted { get; set; }
    public int revision { get; set; }
    public string value { get; set; }
}

public class CredentialInput
{
    public CredentialAuthenticationProtocol authenticationProtocol { get; set; }
    public CredentialAuthenticationProtocolVariant authenticationProtocolVariant { get; set; }
    public string externalCredential { get; set; }
    public string principalName { get; set; }
    public CredentialPrincipalType principalType { get; set; }
    public Apex.System.Map<string, CredentialValueInput> credentials { get; set; }
}

public class Credential
{
    public CredentialAuthenticationProtocol authenticationProtocol { get; set; }
    public CredentialAuthenticationProtocolVariant authenticationProtocolVariant { get; set; }
    public string externalCredential { get; set; }
    public string principalName { get; set; }
    public CredentialPrincipalType principalType { get; set; }
    public CredentialAuthenticationStatus authenticationStatus { get; set; }
    public Apex.System.Map<string, CredentialValue> credentials { get; set; }
}

public class OAuthCredentialAuthUrlInput
{
    public string externalCredential { get; set; }
    public string principalName { get; set; }
    public CredentialPrincipalType principalType { get; set; }
    public string returnUrl { get; set; }
}

public class OAuthCredentialAuthUrl
{
    public string authenticationUrl { get; set; }
    public string externalCredential { get; set; }
    public string principalName { get; set; }
    public CredentialPrincipalType principalType { get; set; }
}

public class FollowingPage
{
    public string currentPageUrl { get; set; }
    public Apex.System.List<object> following { get; set; }
    public string nextPageUrl { get; set; }
    public string previousPageUrl { get; set; }
    public int total { get; set; }
}
public static partial class ChatterUsers
{
    public static FollowingPage getFollowings(string communityId, string userId)
    {
        if (Test.Running) throw new UnsupportedOperationException("ConnectApi methods are not supported in data siloed tests. Please use @IsTest(SeeAllData=true).");
        return new FollowingPage { following = new Apex.System.List<object>() };
    }

    public static FollowingPage getFollowings(string communityId, string userId, int pageParam, int pageSize) => getFollowings(communityId, userId);
}

// In-memory store for named credentials, external credentials and user credentials.
public static partial class NamedCredentials
{
    private static readonly Dictionary<string, ExternalCredential> External = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, NamedCredential> Named = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, Credential> Stored = new(StringComparer.OrdinalIgnoreCase);
    private static int sequence;

    internal static void Reset()
    {
        External.Clear();
        Named.Clear();
        Stored.Clear();
        sequence = 0;
    }

    private static string NextId(string prefix) => prefix + "000000" + (++sequence).ToString("000000");

    private static Apex.System.List<TOut> Each<TIn, TOut>(IEnumerable<TIn> items, Func<TIn, TOut> map) =>
        new((items ?? Enumerable.Empty<TIn>()).Select(map));

    private static void Require(string value, string what)
    {
        if (string.IsNullOrWhiteSpace(value)) throw new ConnectApiException(what + " is required.");
    }

    private static T Find<T>(Dictionary<string, T> store, string name, string what) =>
        name != null && store.TryGetValue(name, out var found) ? found : throw new ConnectApiException(what + " " + name + " doesn't exist.");

    private static Apex.System.List<CredentialCustomHeader> Headers(IEnumerable<CredentialCustomHeaderInput> items) =>
        Each(items, h => new CredentialCustomHeader { headerName = h.headerName, headerValue = h.headerValue, id = h.id ?? NextId("0pu"), sequenceNumber = h.sequenceNumber });

    private static Apex.System.List<ExternalCredentialParameter> Parameters(IEnumerable<ExternalCredentialParameterInput> items) =>
        Each(items, p => new ExternalCredentialParameter { parameterDescription = p.parameterDescription, parameterName = p.parameterName, parameterType = p.parameterType, parameterValue = p.parameterValue });

    public static ExternalCredential createExternalCredential(ExternalCredentialInput requestBody)
    {
        if (requestBody == null) throw new ConnectApiException("requestBody is required.");
        Require(requestBody.developerName, "developerName");
        Require(requestBody.masterLabel, "masterLabel");
        if (External.ContainsKey(requestBody.developerName)) throw new ConnectApiException("External credential " + requestBody.developerName + " already exists.");
        var status = requestBody.authenticationProtocol == CredentialAuthenticationProtocol.Custom
            ? CredentialAuthenticationStatus.Unknown : CredentialAuthenticationStatus.NotConfigured;
        var created = new ExternalCredential
        {
            id = NextId("0pt"),
            developerName = requestBody.developerName,
            masterLabel = requestBody.masterLabel,
            authenticationProtocol = requestBody.authenticationProtocol,
            authenticationProtocolVariant = requestBody.authenticationProtocolVariant,
            authenticationStatus = status,
            customHeaders = Headers(requestBody.customHeaders),
            parameters = Parameters(requestBody.parameters),
            principals = Each(requestBody.principals, p => new ExternalCredentialPrincipal
            {
                id = NextId("0pu"),
                principalName = p.principalName,
                principalType = p.principalType,
                sequenceNumber = p.sequenceNumber,
                authenticationStatus = status,
                parameters = Parameters(p.parameters),
                principalAccess = new Apex.System.List<ExternalCredentialPrincipalAccess>()
            }),
            relatedNamedCredentials = new Apex.System.List<NamedCredential>(),
            url = "/services/data/v62.0/named-credentials/external-credentials/" + requestBody.developerName
        };
        External[created.developerName] = created;
        return created;
    }

    public static ExternalCredential getExternalCredential(string developerName) => Find(External, developerName, "External credential");

    public static ExternalCredentialList getExternalCredentials() => new() { externalCredentials = new Apex.System.List<ExternalCredential>(External.Values) };

    public static NamedCredential createNamedCredential(NamedCredentialInput requestBody)
    {
        if (requestBody == null) throw new ConnectApiException("requestBody is required.");
        Require(requestBody.developerName, "developerName");
        Require(requestBody.masterLabel, "masterLabel");
        if (Named.ContainsKey(requestBody.developerName)) throw new ConnectApiException("Named credential " + requestBody.developerName + " already exists.");
        var linked = Each(requestBody.externalCredentials, e => getExternalCredential(e.developerName));
        var options = requestBody.calloutOptions ?? new NamedCredentialCalloutOptionsInput { generateAuthorizationHeader = true };
        var created = new NamedCredential
        {
            id = NextId("0XA"),
            developerName = requestBody.developerName,
            masterLabel = requestBody.masterLabel,
            description = requestBody.description,
            calloutUrl = requestBody.calloutUrl,
            type = requestBody.type,
            authenticationStatus = linked.Count > 0 ? linked[0].authenticationStatus : CredentialAuthenticationStatus.NotConfigured,
            calloutOptions = new NamedCredentialCalloutOptions
            {
                allowMergeFieldsInBody = options.allowMergeFieldsInBody,
                allowMergeFieldsInHeader = options.allowMergeFieldsInHeader,
                generateAuthorizationHeader = options.generateAuthorizationHeader
            },
            customHeaders = Headers(requestBody.customHeaders),
            externalCredentials = linked,
            parameters = Each(requestBody.parameters, p => new NamedCredentialParameter { parameterName = p.parameterName, parameterType = p.parameterType, parameterValue = p.parameterValue }),
            url = "/services/data/v62.0/named-credentials/named-credential-setup/" + requestBody.developerName
        };
        Named[created.developerName] = created;
        foreach (var e in linked) e.relatedNamedCredentials.add(created);
        return created;
    }

    public static NamedCredential getNamedCredential(string developerName) => Find(Named, developerName, "Named credential");

    public static NamedCredentialList getNamedCredentials() => new() { namedCredentials = new Apex.System.List<NamedCredential>(Named.Values) };

    private static string Key(string external, string principal, CredentialPrincipalType type) => external + "|" + principal + "|" + type;

    private static void Mark(string external, string principal, CredentialPrincipalType type, CredentialAuthenticationStatus status)
    {
        if (external == null || !External.TryGetValue(external, out var e)) return;
        foreach (var p in e.principals)
            if (p.principalType == type && string.Equals(p.principalName, principal, StringComparison.OrdinalIgnoreCase)) p.authenticationStatus = status;
        e.authenticationStatus = status;
    }

    private static Credential Save(CredentialInput input, Credential target)
    {
        if (input == null) throw new ConnectApiException("requestBody is required.");
        Require(input.externalCredential, "externalCredential");
        target ??= new Credential
        {
            authenticationProtocol = input.authenticationProtocol,
            authenticationProtocolVariant = input.authenticationProtocolVariant,
            externalCredential = input.externalCredential,
            principalName = input.principalName,
            principalType = input.principalType,
            credentials = new Apex.System.Map<string, CredentialValue>()
        };
        target.authenticationStatus = CredentialAuthenticationStatus.Configured;
        if (input.credentials != null)
            foreach (var pair in input.credentials)
                target.credentials.put(pair.Key, new CredentialValue { encrypted = pair.Value.encrypted, revision = pair.Value.revision, value = pair.Value.encrypted ? null : pair.Value.value });
        Stored[Key(input.externalCredential, input.principalName, input.principalType)] = target;
        Mark(input.externalCredential, input.principalName, input.principalType, CredentialAuthenticationStatus.Configured);
        return target;
    }

    public static Credential createCredential(CredentialInput requestBody)
    {
        if (requestBody != null && Stored.ContainsKey(Key(requestBody.externalCredential, requestBody.principalName, requestBody.principalType)))
            throw new ConnectApiException("A credential already exists for this principal.");
        return Save(requestBody, null);
    }

    public static Credential createCredential(CredentialInput requestBody, CreateCredentialAction action) =>
        getCredential(requestBody?.externalCredential, requestBody?.principalName, requestBody?.principalType ?? default);

    public static Credential updateCredential(CredentialInput requestBody)
    {
        getCredential(requestBody?.externalCredential, requestBody?.principalName, requestBody?.principalType ?? default);
        return Save(requestBody, null);
    }

    public static Credential patchCredential(CredentialInput requestBody) =>
        Save(requestBody, getCredential(requestBody?.externalCredential, requestBody?.principalName, requestBody?.principalType ?? default));

    public static Credential getCredential(string externalCredential, string principalName, CredentialPrincipalType principalType) =>
        Find(Stored, Key(externalCredential, principalName, principalType), "Credential for");

    public static void deleteCredential(string externalCredential, string principalName, CredentialPrincipalType principalType)
    {
        getCredential(externalCredential, principalName, principalType);
        Stored.Remove(Key(externalCredential, principalName, principalType));
        Mark(externalCredential, principalName, principalType, CredentialAuthenticationStatus.NotConfigured);
    }

    public static void deleteCredential(string externalCredential, string principalName, CredentialPrincipalType principalType, IEnumerable<string> authenticationParameters)
    {
        if (authenticationParameters == null) { deleteCredential(externalCredential, principalName, principalType); return; }
        var c = getCredential(externalCredential, principalName, principalType);
        foreach (var name in authenticationParameters) c.credentials.remove(name);
    }

    public static OAuthCredentialAuthUrl getOAuthCredentialAuthUrl(OAuthCredentialAuthUrlInput requestBody)
    {
        if (requestBody == null) throw new ConnectApiException("requestBody is required.");
        return new OAuthCredentialAuthUrl
        {
            authenticationUrl = "https://moxygen-sharp.my.salesforce.com/services/auth/xds/" + requestBody.externalCredential,
            externalCredential = requestBody.externalCredential,
            principalName = requestBody.principalName,
            principalType = requestBody.principalType
        };
    }
}
