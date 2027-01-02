using User = Apex.SObjects.User;

namespace Apex.System;

public static partial class Auth
{
    public static partial class AuthToken
    {
        public static Map<string, string> getAccessTokenMap(string authProviderId, string providerName)
        {
            var map = new Map<string, string>();
            map.put(UserInfo.getUserId(), "local-token");
            return map;
        }

        public static Map<string, string> refreshAccessToken(string authProviderId, string providerName, string oldAccessToken)
        {
            var map = new Map<string, string>();
            map.put("AccessToken", "local-token");
            map.put("RefreshError", null);
            return map;
        }

        public static bool revokeAccess(string authProviderId, string providerName, string userId, string remoteIdentifier) => true;
    }

    public class AuthProviderPluginException : Exception
    {
        public AuthProviderPluginException() { }
        public AuthProviderPluginException(string message) : base(message) { }
        public AuthProviderPluginException(global::System.Exception inner) : base(inner) { }
        public AuthProviderPluginException(string message, global::System.Exception inner) : base(message, inner) { }
    }

    public class DiscoveryCustomErrorException : Exception
    {
        public DiscoveryCustomErrorException() { }
        public DiscoveryCustomErrorException(string message) : base(message) { }
        public DiscoveryCustomErrorException(global::System.Exception inner) : base(inner) { }
        public DiscoveryCustomErrorException(string message, global::System.Exception inner) : base(message, inner) { }
    }

    public partial class UserData
    {
        public string identifier { get; set; }
        public string firstName { get; set; }
        public string lastName { get; set; }
        public string fullName { get; set; }
        public string email { get; set; }
        public string link { get; set; }
        public string username { get; set; }
        public string locale { get; set; }
        public string provider { get; set; }
        public string siteLoginUrl { get; set; }
        public Map<string, string> attributeMap { get; set; }
        public string idToken { get; set; }
        public string userInfoJSONString { get; set; }

        public UserData(string identifier, string firstName, string lastName, string fullName, string email, string link, string username, string locale, string provider, string siteLoginUrl, Map<string, string> attributeMap)
        {
            this.identifier = identifier; this.firstName = firstName; this.lastName = lastName; this.fullName = fullName;
            this.email = email; this.link = link; this.username = username; this.locale = locale; this.provider = provider;
            this.siteLoginUrl = siteLoginUrl; this.attributeMap = attributeMap;
        }

        public UserData(string identifier, string firstName, string lastName, string fullName, string email, string link, string username, string locale, string provider, string siteLoginUrl, Map<string, string> attributeMap, string idToken, string userInfoJSONString)
            : this(identifier, firstName, lastName, fullName, email, link, username, locale, provider, siteLoginUrl, attributeMap)
        {
            this.idToken = idToken; this.userInfoJSONString = userInfoJSONString;
        }
    }

    public interface RegistrationHandler
    {
        User createUser(ID portalId, UserData data);
        void updateUser(ID userId, ID portalId, UserData data);
    }

    public interface ConfirmUserRegistrationHandler
    {
        ID confirmUser(ID userId, ID tpalId, ID portalId, UserData data);
    }

    public interface SamlJitHandler
    {
        User createUser(ID samlSsoProviderId, ID communityId, ID portalId, string federationIdentifier, Map<string, string> attributes, string assertion);
        void updateUser(ID userId, ID samlSsoProviderId, ID communityId, ID portalId, string federationIdentifier, Map<string, string> attributes, string assertion);
    }

    public partial class AuthProviderCallbackState
    {
        public Map<string, string> headers { get; set; }
        public string body { get; set; }
        public Map<string, string> queryParameters { get; set; }

        public AuthProviderCallbackState(Map<string, string> headers, string body, Map<string, string> queryParameters)
        {
            this.headers = headers; this.body = body; this.queryParameters = queryParameters;
        }
    }

    public partial class AuthProviderTokenResponse
    {
        public string provider { get; set; }
        public string oauthToken { get; set; }
        public string oauthSecretOrRefreshToken { get; set; }
        public string state { get; set; }
        public string idToken { get; set; }

        public AuthProviderTokenResponse(string provider, string oauthToken, string oauthSecretOrRefreshToken, string state)
        {
            this.provider = provider; this.oauthToken = oauthToken; this.oauthSecretOrRefreshToken = oauthSecretOrRefreshToken; this.state = state;
        }

        public AuthProviderTokenResponse(string provider, string oauthToken, string oauthSecretOrRefreshToken, string state, string idToken)
            : this(provider, oauthToken, oauthSecretOrRefreshToken, state) => this.idToken = idToken;
    }

    public partial class OAuthRefreshResult
    {
        public string accessToken { get; set; }
        public string refreshToken { get; set; }
        public string error { get; set; }

        public OAuthRefreshResult(string accessToken, string refreshToken) { this.accessToken = accessToken; this.refreshToken = refreshToken; }
        public OAuthRefreshResult(string accessToken, string refreshToken, string error) : this(accessToken, refreshToken) => this.error = error;
    }

    // Apex implements the required methods without `override`, so they dispatch by reflection.
    public abstract class AuthProviderPluginClass
    {
        private object Dispatch(string name, params object[] args)
        {
            var method = GetType().GetMethods(global::System.Reflection.BindingFlags.Public | global::System.Reflection.BindingFlags.Instance)
                .FirstOrDefault(m => m.Name == name && m.DeclaringType != typeof(AuthProviderPluginClass) && m.GetParameters().Length == args.Length)
                ?? throw new AuthProviderPluginException(name + " is not implemented");
            try { return method.Invoke(this, args); }
            catch (global::System.Reflection.TargetInvocationException e) when (e.InnerException != null)
            {
                global::System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(e.InnerException).Throw();
                throw;
            }
        }

        public virtual string getCustomMetadataType() => (string)Dispatch(nameof(getCustomMetadataType));
        public virtual PageReference initiate(Map<string, string> authProviderConfiguration, string stateToPropagate) => (PageReference)Dispatch(nameof(initiate), authProviderConfiguration, stateToPropagate);
        public virtual AuthProviderTokenResponse handleCallback(Map<string, string> authProviderConfiguration, AuthProviderCallbackState callbackState) => (AuthProviderTokenResponse)Dispatch(nameof(handleCallback), authProviderConfiguration, callbackState);
        public virtual UserData getUserInfo(Map<string, string> authProviderConfiguration, AuthProviderTokenResponse response) => (UserData)Dispatch(nameof(getUserInfo), authProviderConfiguration, response);
        public virtual OAuthRefreshResult refresh(Map<string, string> authProviderConfiguration, string refreshToken) => new(null, refreshToken, "Refresh is not supported");
    }
}

public interface SandboxContext
{
    ID organizationId();
    ID sandboxId();
    string sandboxName();
}

public interface SandboxPostCopy
{
    void runApexClass(SandboxContext context);
}

public static partial class Test
{
    private sealed class LocalSandboxContext : SandboxContext
    {
        public ID Org, Sandbox;
        public string Name;
        public ID organizationId() => Org;
        public ID sandboxId() => Sandbox;
        public string sandboxName() => Name;
    }

    public static void testSandboxPostCopyScript(SandboxPostCopy script, ID organizationId, ID sandboxId, string sandboxName) =>
        Script(script, "testSandboxPostCopyScript").runApexClass(new LocalSandboxContext { Org = organizationId, Sandbox = sandboxId, Name = sandboxName });

    public static void testSandboxPostCopyScript(SandboxPostCopy script, ID organizationId, ID sandboxId, string sandboxName, bool runAsAutoProcUser)
    {
        if (runAsAutoProcUser) AsAutoProcess(() => testSandboxPostCopyScript(script, organizationId, sandboxId, sandboxName));
        else testSandboxPostCopyScript(script, organizationId, sandboxId, sandboxName);
    }
}
