using global::System.Globalization;
using global::System.Text.Json.Nodes;
using User = Apex.SObjects.User;

namespace Apex.System;

public enum ApplicationReadWriteMode { DEFAULT, READ_ONLY }

public class ResetPasswordResult
{
    private readonly string password;
    internal ResetPasswordResult(string password) => this.password = password;
    public string getPassword() => password;
}

public partial class System
{
    public static int purgeOldAsyncJobs(Date dt) => 0;
    public static ApplicationReadWriteMode getApplicationReadWriteMode() => ApplicationReadWriteMode.DEFAULT;
    public static void setPassword(ID userId, string password)
    {
        if (userId == null || string.IsNullOrEmpty(password)) throw new InvalidParameterValueException("Invalid user or password");
    }
    public static ResetPasswordResult resetPassword(ID userId, bool sendUserEmail) => new("Local-" + Guid.NewGuid().ToString("N")[..12]);
    public static ResetPasswordResult resetPasswordWithEmailTemplate(ID userId, bool sendUserEmail, string emailTemplateName) => resetPassword(userId, sendUserEmail);
}

public interface WebServiceMock
{
    void doInvoke(object stub, object request, Map<string, object> response, string endpoint, string soapAction, string requestName, string responseNS, string responseName, string responseType);
}

public static partial class WebServiceCallout
{
    public static void invoke(object stub, object request, Map<string, object> response, List<string> infoArray)
    {
        var mock = Test.SoapMock;
        Wide15CCompat.CheckCallout(mock);
        CalloutGuard.Check();
        Limits.recordCallout();
        string At(int i) => infoArray != null && i < infoArray.size() ? infoArray.get(i) : null;
        mock.doInvoke(stub, request, response, At(0), At(1), At(3), At(4), At(5), At(6));
    }
}

public static partial class Test
{
    internal static WebServiceMock SoapMock;
    public static void enableChangeDataCapture() => EventBusRuntime.EnableCapture();
}

public class Collator : Comparator<string>
{
    private static readonly Collator Instance = new();
    private Collator() { }
    public static Collator getInstance() => Instance;
    public int compare(string o1, string o2) => string.Compare(o1, o2, CultureInfo.InvariantCulture, CompareOptions.None);
}

public static partial class Site
{
    private const string Base = "https://moxygen-sharp.local";
    public static string getBaseUrl() => Base;
    public static string getBaseSecureUrl() => Base;
    public static string getBaseRequestUrl() => Base;
    public static string getBaseCustomUrl() => Base;
    public static string getBaseInsecureUrl() => "http://moxygen-sharp.local";
    public static string getPathPrefix() => "";
    public static string getOriginalUrl() => null;
    public static string getCurrentSiteUrl() => Base + "/";
    public static string getCustomWebAddress() => "";
    public static string getSiteId() => null;
    public static string getSiteType() => "ChatterNetwork";
    public static string getSiteTypeLabel() => "Experience Builder Site";
    public static string getMasterLabel() => "local";
    public static string getAdminId() => UserInfo.getUserId();
    public static string getAdminEmail() => UserInfo.getUserEmail();
    public static string getGuestUserId() => null;
    public static string getErrorMessage() => "";
    public static string getErrorDescription() => "";
    public static string getExperienceId() => null;
    public static void setExperienceId(string expIdValue) { }
    public static string getPasswordPolicyStatement() => "Your password must be at least 8 characters long.";
    public static PageReference getTemplate() => new("/StdExceptionTemplate");
    public static bool isPasswordExpired() => false;
    public static bool isRegistrationEnabled() => false;
    public static bool isValidUsername(string username) => username != null && global::System.Text.RegularExpressions.Regex.IsMatch(username, @"^[^@\s]+@[^@\s]+\.[^@\s]+$");
    public static bool forgotPassword(string username) => isValidUsername(username);
    public static bool forgotPassword(string username, string emailTemplate) => isValidUsername(username);
    public static PageReference login(string username, string password, string startUrl) => null;
    public static PageReference changePassword(string newPassword, string verifyNewPassword) => changePassword(newPassword, verifyNewPassword, null);
    public static PageReference changePassword(string newPassword, string verifyNewPassword, string oldPassword) => null;
    public static void validatePassword(User user, string password, string confirmPassword)
    {
        if (password != confirmPassword) throw new SecurityException("Your passwords didn't match.");
    }
    public static string createExternalUser(User user, string accountId) => null;
    public static string createExternalUser(User user, string accountId, string password) => null;
    public static string createExternalUser(User user, string accountId, string password, bool sendEmailConfirmation) => null;
    public static string createPortalUser(SObject user, string accountId, string password) => null;
    public static string createPortalUser(SObject user, string accountId, string password, bool sendEmailConfirmation) => null;
    public static string createPersonAccountPortalUser(SObject user, string ownerId, string password) => null;
    public static string createPersonAccountPortalUser(SObject user, string ownerId, string recordTypeId, string password) => null;
}

public static partial class Network
{
    public static PageReference forwardToAuthPage(string startUrl) => new("/login?startURL=" + Uri.EscapeDataString(startUrl ?? ""));
    public static PageReference forwardToAuthPage(string startUrl, string displayType) => forwardToAuthPage(startUrl);
    public static string createExternalUserAsync(SObject user, SObject contact, SObject account) => null;
    public static int loadAllPackageDefaultNetworkPulseSettings() => 0;
    public static int loadAllPackageDefaultNetworkWorkspaceMetricSettings() => 0;
}

public static partial class FeatureManagement
{
    private static readonly Dictionary<string, object> Values = new(StringComparer.OrdinalIgnoreCase);
    private static T Get<T>(string name, T fallback) => name != null && Values.TryGetValue(name, out var v) && v is T t ? t : fallback;
    public static bool checkPackageBooleanValue(string apiName) => Get(apiName, false);
    public static Date checkPackageDateValue(string apiName) => Get<Date>(apiName, null);
    public static void setPackageBooleanValue(string apiName, bool value) => Values[apiName] = value;
    public static void setPackageDateValue(string apiName, Date value) => Values[apiName] = value;
    public static void setPackageIntegerValue(string apiName, int value) => Values[apiName] = value;
    internal static int IntValue(string apiName) => Get(apiName, 0);
    public static void changeProtection(string apiName, string typeApiName, string protection) { }
}

public partial class Database
{
    public class DeletedRecord
    {
        private readonly ID id;
        private readonly Datetime when;
        internal DeletedRecord(ID id, Datetime when) { this.id = id; this.when = when; }
        public ID getId() => id;
        public Datetime getDeletedDate() => when;
    }

    public class GetDeletedResult
    {
        public List<DeletedRecord> getDeletedRecords() => new();
        public Datetime getEarliestDateAvailable() => Datetime.now().addDays(-15);
        public Datetime getLatestDateCovered() => Datetime.now();
    }

    public class GetUpdatedResult
    {
        private readonly List<ID> ids;
        internal GetUpdatedResult(List<ID> ids) => this.ids = ids;
        public List<ID> getIds() => ids;
        public Datetime getLatestDateCovered() => Datetime.now();
    }

    public static GetDeletedResult getDeleted(string sobjectType, Datetime startDate, Datetime endDate) => new();

    public static GetUpdatedResult getUpdated(string sobjectType, Datetime startDate, Datetime endDate)
    {
        var ids = new List<ID>();
        foreach (var row in CorpusApiRuntime.All(sobjectType))
        {
            var stamp = GeneratedFieldAccess.Stamp(row.Peek("SystemModstamp") ?? row.Peek("LastModifiedDate"));
            if (stamp != null && stamp.getTime() >= startDate.getTime() && stamp.getTime() <= endDate.getTime()) ids.add(row.Id);
        }
        return new GetUpdatedResult(ids);
    }
}

public static partial class Auth
{
    public enum VerificationMethod { EMAIL, SALESFORCE_U2F, SMS, TOTP, U2F, SALESFORCE_AUTHENTICATOR, PASSWORD, BUILT_IN_AUTHENTICATOR }
    public enum VerificationPolicy { TWOFACTOR, HIGH_ASSURANCE, PAGE_ACCESS, STEPUP }
    public enum SessionLevel { LOW, STANDARD, HIGH_ASSURANCE }
    public enum LoginDiscoveryMethod { ExternalId, Email, Phone }

    public class VerificationResult
    {
        public string message { get; set; }
        public PageReference redirect { get; set; }
        public bool success { get; set; }
        public VerificationResult(PageReference redirect, bool success, string message) { this.redirect = redirect; this.success = success; this.message = message; }
    }

    public interface LoginDiscoveryHandler { PageReference login(string identifier, string startUrl, Map<string, string> requestAttributes); }
    public interface MyDomainLoginDiscoveryHandler { PageReference login(string identifier, string startUrl, Map<string, string> requestAttributes); }
    public interface ConfigurableSelfRegHandler { ID createUser(ID accountId, ID profileId, Map<SObjectField, string> registrationAttributes, string password); }
    internal static string B64Url(byte[] b) => Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    internal static byte[] FromB64Url(string s)
    {
        s = s.Replace('-', '+').Replace('_', '/');
        return Convert.FromBase64String(s.PadRight(s.Length + (4 - s.Length % 4) % 4, '='));
    }

    public class JWT
    {
        private string iss, sub, aud;
        private int validity = 300;
        private int nbf;
        private Map<string, object> claims = new();
        public string getIss() => iss;
        public void setIss(string iss) => this.iss = iss;
        public string getSub() => sub;
        public void setSub(string sub) => this.sub = sub;
        public string getAud() => aud;
        public void setAud(string aud) => this.aud = aud;
        public int getValidityLength() => validity;
        public void setValidityLength(int validityLength) => validity = validityLength;
        public int getNbfClockSkew() => nbf;
        public void setNbfClockSkew(int nbfClockSkew) => nbf = nbfClockSkew;
        public Map<string, object> getAdditionalClaims() => claims;
        public void setAdditionalClaims(Map<string, object> additionalClaims) => claims = additionalClaims ?? new();

        public string toJSONString()
        {
            var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            var o = new JsonObject();
            if (iss != null) o["iss"] = iss;
            if (sub != null) o["sub"] = sub;
            if (aud != null) o["aud"] = aud;
            o["iat"] = now;
            o["exp"] = now + validity;
            if (nbf > 0) o["nbf"] = now - nbf;
            foreach (var k in claims.keySet()) o[k] = JsonNode.Parse(JSON.serialize(claims.get(k)));
            return o.ToJsonString();
        }
    }

    public class JWS
    {
        private readonly string payload;
        public JWS(JWT jwt, string certDevName) : this(jwt.toJSONString(), certDevName) { }
        public JWS(string payload, string certDevName) => this.payload = payload;
        public string getCompactSerialization()
        {
            var head = B64Url(global::System.Text.Encoding.UTF8.GetBytes("{\"alg\":\"RS256\"}")) + "." + B64Url(global::System.Text.Encoding.UTF8.GetBytes(payload));
            return head + "." + B64Url(global::System.Security.Cryptography.SHA256.HashData(global::System.Text.Encoding.UTF8.GetBytes(head)));
        }
    }

    public class JWTBearerTokenExchange
    {
        private readonly string endpoint;
        private readonly JWS jws;
        private HttpResponse response;
        public JWTBearerTokenExchange(string tokenEndpoint, JWS jws) { endpoint = tokenEndpoint; this.jws = jws; }
        public string getGrantType() => "urn:ietf:params:oauth:grant-type:jwt-bearer";
        public string getTokenEndpoint() => endpoint;
        public JWS getJWS() => jws;
        public HttpResponse getHttpResponse()
        {
            if (response != null) return response;
            var req = new HttpRequest();
            req.setEndpoint(endpoint);
            req.setMethod("POST");
            req.setHeader("Content-Type", "application/x-www-form-urlencoded");
            req.setBody("grant_type=" + Uri.EscapeDataString(getGrantType()) + "&assertion=" + jws.getCompactSerialization());
            return response = new Http().send(req);
        }
        public string getAccessToken() => JsonNode.Parse(getHttpResponse().getBody())?["access_token"]?.GetValue<string>();
    }

    public static class JWTUtil
    {
        public static JWT parseJWTFromStringWithoutValidation(string incomingJWT)
        {
            var parts = incomingJWT?.Split('.');
            if (parts == null || parts.Length < 2) throw new JWTValidationException("Invalid JWT");
            var o = JsonNode.Parse(global::System.Text.Encoding.UTF8.GetString(FromB64Url(parts[1]))).AsObject();
            var jwt = new JWT();
            var extra = new Map<string, object>();
            foreach (var (k, v) in o)
            {
                if (k == "iss") jwt.setIss(v?.ToString());
                else if (k == "sub") jwt.setSub(v?.ToString());
                else if (k == "aud") jwt.setAud(v?.ToString());
                else extra.put(k, v == null ? null : JSON.deserializeUntyped(v.ToJsonString()));
            }
            jwt.setAdditionalClaims(extra);
            return jwt;
        }
    }

    public class JWTValidationException : Exception
    {
        public JWTValidationException() { }
        public JWTValidationException(string message) : base(message) { }
        public JWTValidationException(global::System.Exception inner) : base(inner) { }
        public JWTValidationException(string message, global::System.Exception inner) : base(message, inner) { }
    }

    public partial class AuthConfiguration
    {
        private readonly string communityUrl, startUrl;
        public AuthConfiguration(string communityUrl, string startUrl) { this.communityUrl = communityUrl; this.startUrl = startUrl; }
        public AuthConfiguration(ID networkId, string startUrl) { this.startUrl = startUrl; }
        public string getStartUrl() => startUrl;
        public bool getUsernamePasswordEnabled() => true;
        public bool getSelfRegistrationEnabled() => false;
        public string getSelfRegistrationUrl() => null;
        public string getForgotPasswordUrl() => "/secur/forgotpassword.jsp";
        public string getDefaultProfileForRegistration() => null;
        public bool isCommunityUsingSiteAsContainer() => false;
        public List<Apex.SObjects.AuthProvider> getAuthProviders() => new();
        private static string Url(string communityUrl, string startUrl, string dev, string path) =>
            (communityUrl ?? "") + path + dev + "?startURL=" + Uri.EscapeDataString(startUrl ?? "");
        public static string getAuthProviderSsoUrl(string communityUrl, string startUrl, string developerName) => Url(communityUrl, startUrl, developerName, "/services/auth/sso/");
        public static string getSamlSsoUrl(string communityUrl, string startUrl, string samlId) => (communityUrl ?? "") + "/saml/authn-request.jsp?saml_request_id=" + samlId;
    }

    public static partial class SessionManagement
    {
        public static Map<string, string> getCurrentSession()
        {
            // Apex tests run without a session.
            if (Test.isRunningTest()) throw new UnexpectedException("Current session unavailable");
            var m = new Map<string, string>();
            m.put("UsersId", UserInfo.getUserId());
            m.put("Username", UserInfo.getUserName());
            m.put("UserType", "Standard");
            m.put("LoginType", "Application");
            m.put("LoginDomain", null);
            m.put("LoginHistoryId", null);
            m.put("LogoutUrl", null);
            m.put("ParentId", null);
            m.put("SessionId", "0Ak000000000001");
            m.put("SessionSecurityLevel", "STANDARD");
            m.put("SessionType", "UI");
            m.put("SourceIp", "127.0.0.1");
            m.put("NumSecondsValid", "7200");
            m.put("CreatedDate", Datetime.now().formatGmt("EEE MMM dd HH:mm:ss 'GMT' yyyy"));
            m.put("LastModifiedDate", Datetime.now().formatGmt("EEE MMM dd HH:mm:ss 'GMT' yyyy"));
            return m;
        }
        public static SessionLevel getRequiredSessionLevelForProfile(string profileId) => SessionLevel.STANDARD;
        public static void setSessionLevel(SessionLevel level) { }
        public static bool inOrgNetworkRange(string ipAddress) => true;
        public static bool validateTotpTokenForUser(string totpCode) => false;
        public static bool validateTotpTokenForUser(string totpCode, string description) => false;
        public static bool validateTotpTokenForKey(string sharedKey, string totpCode) => false;
        public static bool validateTotpTokenForKey(string sharedKey, string totpCode, string description) => false;
        public static bool isIpAllowedForProfile(string profileId, string ipAddress) => true;
    }
}
