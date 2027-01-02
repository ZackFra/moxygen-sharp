using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Apex.System;

public static partial class Auth
{
    public class JWT
    {
        private static readonly HashSet<string> Registered = new() { "iss", "sub", "aud", "iat", "nbf", "exp", "jti" };
        private string iss, sub, aud;
        private int validity = 300;
        private int nbf = 30;
        private Map<string, object> claims;
        private JsonObject parsed;

        internal static JWT FromPayload(JsonObject o)
        {
            var jwt = new JWT { parsed = o, iss = o["iss"]?.ToString(), sub = o["sub"]?.ToString(), aud = "[]", claims = new() };
            if (o["aud"] is JsonArray many) jwt.aud = "[" + string.Join(", ", many.Select(a => a?.ToString())) + "]";
            else if (o["aud"] is { } one) jwt.aud = "[" + one + "]";
            foreach (var (k, v) in o)
            {
                if (k is "iss" or "sub" or "aud") continue;
                jwt.claims.put(k, v == null ? null : k is "exp" or "iat" or "nbf" && long.TryParse(v.ToString(), out var at) ? Datetime.newInstance(at * 1000) : JSON.deserializeUntyped(v.ToJsonString()));
            }
            return jwt;
        }

        private void Own()
        {
            if (parsed != null) throw new NoAccessException("JWTs that are returned from Auth.JWTUtil methods don’t support these Auth.JWT methods: getValidityLength, setValidityLength, getNbfClockSkew, setNbfClockSkew. Use another Auth.JWT method instead.");
        }

        public string getIss() => iss;
        public void setIss(string iss) => this.iss = iss;
        public string getSub() => sub;
        public void setSub(string sub) => this.sub = sub;
        public string getAud() => aud;
        public void setAud(string aud) => this.aud = aud;
        public int getValidityLength() { Own(); return validity; }
        public void setValidityLength(int validityLength) { Own(); validity = validityLength; }
        public int getNbfClockSkew() { Own(); return nbf; }
        public void setNbfClockSkew(int nbfClockSkew) { Own(); nbf = nbfClockSkew; }
        public Map<string, object> getAdditionalClaims() => claims;
        public void setAdditionalClaims(Map<string, object> additionalClaims) => claims = additionalClaims;

        public string toJSONString()
        {
            var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            var o = new JsonObject();
            if (iss != null) o["iss"] = iss;
            if (sub != null) o["sub"] = sub;
            if (aud != null) o["aud"] = aud;
            if (parsed != null)
            {
                foreach (var k in new[] { "iat", "nbf", "exp", "jti" }) if (parsed[k] is { } v) o[k] = v.DeepClone();
            }
            else
            {
                o["iat"] = now;
                o["nbf"] = now - nbf;
                o["exp"] = now + validity;
                o["jti"] = Guid.NewGuid().ToString();
            }
            if (claims != null)
                foreach (var k in claims.keySet())
                    if (!Registered.Contains(k)) o[k] = JsonNode.Parse(JSON.serialize(claims.get(k)));
            return o.ToJsonString();
        }
    }

    public static class JWTUtil
    {
        public static JWT parseJWTFromStringWithoutValidation(string incomingJWT)
        {
            try
            {
                var parts = incomingJWT?.Split('.');
                if (parts is { Length: 3 })
                {
                    static JsonObject Part(string s) => JsonNode.Parse(global::System.Text.Encoding.UTF8.GetString(FromB64Url(s))).AsObject();
                    var alg = Part(parts[0])["alg"]?.ToString();
                    if (alg != null && !alg.Equals("none", StringComparison.OrdinalIgnoreCase)) return JWT.FromPayload(Part(parts[1]));
                }
            }
            catch (global::System.Exception e) when (e is FormatException or global::System.Text.Json.JsonException or InvalidOperationException or ArgumentException) { }
            throw new JWTValidationException("We couldn’t parse the incomingJWT value. Check that you’re sending a JWT token.");
        }
    }
}

public static partial class UserManagement
{
    public static string initPasswordlessLogin(ID userId, Auth.VerificationMethod method) => throw new NoAccessException("Invalid Apex Context");
    public static Auth.VerificationResult verifyPasswordlessLogin(ID userId, Auth.VerificationMethod method, string identifier, string code, string startUrl) =>
        throw new NoAccessException("Invalid Apex Context");


    public static PageReference registerVerificationMethod(Auth.VerificationMethod method, string startUrl) =>
        method == Auth.VerificationMethod.EMAIL
            ? throw new InvalidParameterValueException("This user is already registered for this verification method.")
            : new PageReference("/identity/twofactor/registrationInterstitial.apexp?fr=0&m=0&retURL=" + UrlCodec.Encode(startUrl ?? "/", "UTF-8"));

    public static void deregisterVerificationMethod(ID userId, Auth.VerificationMethod method) =>
        throw new InvalidParameterValueException("This verification method was removed.");

    public static void obfuscateUser(ID userId) => obfuscateUser(userId, null);
    public static void obfuscateUser(ID userId, string username) =>
        throw new NoAccessException("Insufficient access: org must enable \"Scramble Specific Users’ Data\" under User Management Settings to call this method.");

    public static string formatPhoneNumber(string countryCode, string phoneNumber)
    {
        if (string.IsNullOrWhiteSpace(countryCode)) throw new InvalidParameterValueException("Provide a country code.");
        var code = countryCode.Trim().TrimStart('+');
        if (!Regex.IsMatch(code, "^[0-9]{1,3}$")) throw new InvalidParameterValueException("Provide a valid country code.");
        if (string.IsNullOrWhiteSpace(phoneNumber)) throw new InvalidParameterValueException("Provide a phone number.");
        var digits = Regex.Replace(phoneNumber, "[^0-9]", "");
        if (digits.Length < 3) throw new InvalidParameterValueException("Provide a valid phone number.");
        return "+" + code + " " + digits;
    }
}
