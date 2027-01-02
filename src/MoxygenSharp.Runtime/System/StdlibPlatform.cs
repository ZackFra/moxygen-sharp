using global::System.Collections.Concurrent;
using global::System.Security.Cryptography;

namespace Apex.System;

public static partial class Assert
{
    public static void isInstanceOfType(object instance, Type expectedType) => isInstanceOfType(instance, expectedType, null);
    public static void isInstanceOfType(object instance, Type expectedType, string msg)
    {
        if (!IsInstance(instance, expectedType)) throw new AssertException(msg ?? "Assertion Failed: " + Describe(instance) + " is not an instance of " + expectedType.getName());
    }

    public static void isNotInstanceOfType(object instance, Type expectedType) => isNotInstanceOfType(instance, expectedType, null);
    public static void isNotInstanceOfType(object instance, Type expectedType, string msg)
    {
        if (IsInstance(instance, expectedType)) throw new AssertException(msg ?? "Assertion Failed: " + Describe(instance) + " is an instance of " + expectedType.getName());
    }

    private static string Describe(object value) => value == null ? "null" : Apex.ApexSharp.Extensions.ApexCast.RuntimeTypeName(value);

    private static bool IsInstance(object instance, Type expected)
    {
        if (expected is null) throw new NullPointerException("Argument cannot be null.");
        if (instance == null) return false;
        instance = ApexBoxing.Unbox(instance);
        var clr = expected.clr();
        if (instance is SObject record && clr == typeof(SObject)) return string.Equals(expected.getName(), "SObject", StringComparison.OrdinalIgnoreCase) || string.Equals(expected.getName(), record.ApiName, StringComparison.OrdinalIgnoreCase);
        if (clr == null) return string.Equals(expected.getName(), instance.GetType().Name, StringComparison.OrdinalIgnoreCase);
        clr = ApexBoxing.Clr(Nullable.GetUnderlyingType(clr) ?? clr);
        if (clr.IsGenericType && ApexCovariance.IsInstance(instance, clr)) return true;
        if (clr.IsGenericType && ApexBoxing.Clr(instance.GetType()) is var actual && clr.IsAssignableFrom(actual)) return true;
        if (clr.IsInstanceOfType(instance)) return true;
        if (clr == typeof(decimal)) return instance is int or long or double;
        if (clr == typeof(double)) return instance is int or long or decimal;
        if (clr == typeof(long)) return instance is int;
        return false;
    }
}

public static partial class Crypto
{
    private static readonly ConcurrentDictionary<string, (RSA Rsa, ECDsa Ec)> Certificates = new(StringComparer.OrdinalIgnoreCase);

    private static byte[] Bytes(Blob blob) => blob?.bytes() ?? throw new NullPointerException("Argument cannot be null.");
    private static string Norm(string algorithm) => (algorithm ?? throw new NullPointerException("Argument cannot be null.")).ToUpperInvariant();

    public static Blob generateMac(string algorithmName, Blob input, Blob privateKey)
    {
        var data = Bytes(input);
        var key = Bytes(privateKey);
        return new Blob(Norm(algorithmName) switch
        {
            "HMACMD5" => HMACMD5.HashData(key, data),
            "HMACSHA1" => HMACSHA1.HashData(key, data),
            "HMACSHA256" => HMACSHA256.HashData(key, data),
            "HMACSHA384" => HMACSHA384.HashData(key, data),
            "HMACSHA512" => HMACSHA512.HashData(key, data),
            _ => throw new SecurityException("Unrecognized crypto algorithm: " + algorithmName)
        });
    }

    public static bool verifyHMac(string algorithmName, Blob data, Blob privateKey, Blob macToVerify) =>
        CryptographicOperations.FixedTimeEquals(generateMac(algorithmName, data, privateKey).bytes(), Bytes(macToVerify));

    private static Aes Cipher(string algorithm, Blob key, Blob iv)
    {
        var size = Norm(algorithm) switch
        {
            "AES128" => 16,
            "AES192" => 24,
            "AES256" => 32,
            _ => throw new SecurityException("Unrecognized crypto algorithm: " + algorithm)
        };
        if (Bytes(key).Length != size) throw new InvalidParameterValueException("Invalid private key. Must be " + size + " bytes.");
        if (Bytes(iv).Length != 16) throw new InvalidParameterValueException("Invalid initialization vector. Must be 16 bytes.");
        var aes = Aes.Create();
        aes.Key = key.bytes();
        return aes;
    }

    public static Blob encrypt(string algorithmName, Blob privateKey, Blob initializationVector, Blob clearText)
    {
        using var aes = Cipher(algorithmName, privateKey, initializationVector);
        return new Blob(aes.EncryptCbc(Bytes(clearText), initializationVector.bytes()));
    }

    public static Blob decrypt(string algorithmName, Blob privateKey, Blob initializationVector, Blob cipherText)
    {
        using var aes = Cipher(algorithmName, privateKey, initializationVector);
        try
        {
            return new Blob(aes.DecryptCbc(Bytes(cipherText), initializationVector.bytes()));
        }
        catch (CryptographicException ex)
        {
            throw new SecurityException("Given final block not properly padded", ex);
        }
    }

    private static (bool Ec, HashAlgorithmName Hash) Signature(string algorithm)
    {
        switch (Norm(algorithm))
        {
            case "RSA":
            case "RSA-SHA1": return (false, HashAlgorithmName.SHA1);
            case "RSA-SHA256": return (false, HashAlgorithmName.SHA256);
            case "RSA-SHA384": return (false, HashAlgorithmName.SHA384);
            case "RSA-SHA512": return (false, HashAlgorithmName.SHA512);
            case "ECDSA-SHA256": return (true, HashAlgorithmName.SHA256);
            case "ECDSA-SHA384": return (true, HashAlgorithmName.SHA384);
            case "ECDSA-SHA512": return (true, HashAlgorithmName.SHA512);
            default: throw new SecurityException("Unrecognized crypto algorithm: " + algorithm);
        }
    }

    private static T Guard<T>(Func<T> action)
    {
        try { return action(); }
        catch (CryptographicException ex) { throw new SecurityException(ex.Message, ex); }
    }

    public static Blob sign(string algorithmName, Blob input, Blob privateKey)
    {
        var (ec, hash) = Signature(algorithmName);
        var data = Bytes(input);
        var key = Bytes(privateKey);
        return new Blob(Guard(() =>
        {
            if (ec)
            {
                using var ecdsa = ECDsa.Create();
                ecdsa.ImportPkcs8PrivateKey(key, out _);
                return ecdsa.SignData(data, hash, DSASignatureFormat.Rfc3279DerSequence);
            }

            using var rsa = RSA.Create();
            rsa.ImportPkcs8PrivateKey(key, out _);
            return rsa.SignData(data, hash, RSASignaturePadding.Pkcs1);
        }));
    }

    public static bool verify(string algorithmName, Blob data, Blob signature, Blob publicKey)
    {
        var (ec, hash) = Signature(algorithmName);
        var input = Bytes(data);
        var sig = Bytes(signature);
        var key = Bytes(publicKey);
        return Guard(() =>
        {
            if (ec)
            {
                using var ecdsa = ECDsa.Create();
                ecdsa.ImportSubjectPublicKeyInfo(key, out _);
                return ecdsa.VerifyData(input, sig, hash, DSASignatureFormat.Rfc3279DerSequence);
            }

            using var rsa = RSA.Create();
            rsa.ImportSubjectPublicKeyInfo(key, out _);
            return rsa.VerifyData(input, sig, hash, RSASignaturePadding.Pkcs1);
        });
    }

    // Local stand-in for org certificates: each developer name gets a stable key pair for the process.
    private static (RSA Rsa, ECDsa Ec) Certificate(string name, bool ec)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new SecurityException("No such certificate: " + name);
        return Certificates.GetOrAdd((ec ? "ec:" : "rsa:") + name, _ => ec ? (null, ECDsa.Create(ECCurve.NamedCurves.nistP256)) : (RSA.Create(2048), null));
    }

    public static Blob signWithCertificate(string algorithmName, Blob input, string certDevName)
    {
        var (ec, hash) = Signature(algorithmName);
        var data = Bytes(input);
        var cert = Certificate(certDevName, ec);
        return new Blob(ec ? cert.Ec.SignData(data, hash, DSASignatureFormat.Rfc3279DerSequence) : cert.Rsa.SignData(data, hash, RSASignaturePadding.Pkcs1));
    }

    public static bool verify(string algorithmName, Blob data, Blob signature, string certDevName)
    {
        var (ec, hash) = Signature(algorithmName);
        var input = Bytes(data);
        var sig = Bytes(signature);
        var cert = Certificate(certDevName, ec);
        return Guard(() => ec ? cert.Ec.VerifyData(input, sig, hash, DSASignatureFormat.Rfc3279DerSequence) : cert.Rsa.VerifyData(input, sig, hash, RSASignaturePadding.Pkcs1));
    }

    public static bool areEqualConstantTime(Blob b1, Blob b2) => CryptographicOperations.FixedTimeEquals(Bytes(b1), Bytes(b2));

    public static string signXml(string algorithmName, Dom.XmlNode node, string idAttributeName, string certDevName) =>
        signXml(algorithmName, node, idAttributeName, certDevName, null);

    public static string signXml(string algorithmName, Dom.XmlNode node, string idAttributeName, string certDevName, Dom.XmlNode refChild)
    {
        var (ec, hash) = Signature(algorithmName);
        if (ec) throw new SecurityException("Unrecognized crypto algorithm: " + algorithmName);
        if (node == null) throw new NullPointerException("Argument cannot be null.");
        var cert = Certificate(certDevName, false);
        var element = node.RawElement;
        var doc = element.OwnerDocument;
        var idValue = string.IsNullOrEmpty(idAttributeName) ? null : node.getAttribute(idAttributeName, null);
        const string dsig = "http://www.w3.org/2000/09/xmldsig#";
        var bits = hash.Name.Substring(3);
        var sigAlg = bits == "1" ? dsig + "rsa-sha1" : "http://www.w3.org/2001/04/xmldsig-more#rsa-sha" + bits;
        var digAlg = bits == "1" ? dsig + "sha1" : bits == "384" ? "http://www.w3.org/2001/04/xmldsig-more#sha384" : "http://www.w3.org/2001/04/xmlenc#sha" + bits;
        var content = Encoding.UTF8.GetBytes(element.OuterXml);
        var digest = Convert.ToBase64String(bits switch { "1" => SHA1.HashData(content), "256" => SHA256.HashData(content), "384" => SHA384.HashData(content), _ => SHA512.HashData(content) });
        var info = "<SignedInfo xmlns=\"" + dsig + "\"><CanonicalizationMethod Algorithm=\"http://www.w3.org/2001/10/xml-exc-c14n#\"></CanonicalizationMethod>" +
            "<SignatureMethod Algorithm=\"" + sigAlg + "\"></SignatureMethod><Reference URI=\"" + (idValue == null ? "" : "#" + global::System.Security.SecurityElement.Escape(idValue)) + "\">" +
            "<Transforms><Transform Algorithm=\"" + dsig + "enveloped-signature\"></Transform></Transforms><DigestMethod Algorithm=\"" + digAlg + "\"></DigestMethod>" +
            "<DigestValue>" + digest + "</DigestValue></Reference></SignedInfo>";
        var value = Convert.ToBase64String(cert.Rsa.SignData(Encoding.UTF8.GetBytes(info), hash, RSASignaturePadding.Pkcs1));
        var holder = new global::System.Xml.XmlDocument();
        holder.LoadXml("<Signature xmlns=\"" + dsig + "\">" + info + "<SignatureValue>" + value + "</SignatureValue></Signature>");
        var imported = doc.ImportNode(holder.DocumentElement, true);
        element.InsertBefore(imported, refChild?.RawElement);
        return imported.OuterXml;
    }
}

internal static class UrlCodec
{
    private static Encoding Charset(string encoding)
    {
        if (string.IsNullOrEmpty(encoding)) return Encoding.UTF8;
        try { return Encoding.GetEncoding(encoding); }
        catch (ArgumentException) { throw new StringException("Unsupported encoding: " + encoding); }
    }

    // application/x-www-form-urlencoded, matching java.net.URLEncoder.
    public static string Encode(string input, string encoding)
    {
        var sb = new StringBuilder();
        foreach (var b in Charset(encoding).GetBytes(input ?? ""))
        {
            var c = (char)b;
            if (char.IsAsciiLetterOrDigit(c) || c is '.' or '-' or '*' or '_') sb.Append(c);
            else if (c == ' ') sb.Append('+');
            else sb.Append('%').Append(b.ToString("X2"));
        }

        return sb.ToString();
    }

    public static string Decode(string input, string encoding)
    {
        var charset = Charset(encoding);
        input ??= "";
        var sb = new StringBuilder();
        var bytes = new global::System.Collections.Generic.List<byte>();
        for (var i = 0; i < input.Length; i++)
        {
            var c = input[i];
            if (c == '%' && i + 2 < input.Length && Uri.IsHexDigit(input[i + 1]) && Uri.IsHexDigit(input[i + 2]))
            {
                bytes.Add((byte)((Uri.FromHex(input[i + 1]) << 4) | Uri.FromHex(input[i + 2])));
                i += 2;
                continue;
            }

            if (bytes.Count > 0) { sb.Append(charset.GetString(bytes.ToArray())); bytes.Clear(); }
            sb.Append(c == '+' ? ' ' : c);
        }

        if (bytes.Count > 0) sb.Append(charset.GetString(bytes.ToArray()));
        return sb.ToString();
    }
}

public class Location
{
    private readonly double? lat;
    private readonly double? lon;

    internal Location(double? latitude, double? longitude) { lat = latitude; lon = longitude; }

    public static Location newInstance(double latitude, double longitude) => new(latitude, longitude);
    public static Location newInstance(int latitude, int longitude) => new(latitude, longitude);
    public static Location newInstance(decimal? latitude, decimal? longitude) => new((double)ApexBoxing.V(latitude), (double)ApexBoxing.V(longitude));
    public static Location newInstance(decimal? latitude, decimal longitude) => new((double)ApexBoxing.V(latitude), (double)longitude);
    public static Location newInstance(decimal latitude, decimal? longitude) => new((double)latitude, (double)ApexBoxing.V(longitude));
    public static Location newInstance(decimal? latitude, double longitude) => new((double)ApexBoxing.V(latitude), longitude);
    public static Location newInstance(double latitude, decimal? longitude) => new(latitude, (double)ApexBoxing.V(longitude));
    public static Location newInstance(decimal latitude, decimal longitude) => new((double)latitude, (double)longitude);

    internal static Location FromJson(Map<string, object> json)
    {
        var parts = JsonParts(json);
        return new Location(Coordinate(parts, "latitude"), Coordinate(parts, "longitude"));
    }

    private protected static Dictionary<string, object> JsonParts(Map<string, object> json)
    {
        var parts = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
        foreach (var pair in json) parts[pair.Key] = pair.Value;
        return parts;
    }

    private protected static double? Coordinate(Dictionary<string, object> parts, string key) =>
        parts.TryGetValue(key, out var v) && v != null ? Convert.ToDouble(ApexBoxing.Unbox(v), global::System.Globalization.CultureInfo.InvariantCulture) : null;

    internal virtual Dictionary<string, object> ToJson() => new() { ["latitude"] = lat, ["longitude"] = lon };

    public double latitude => lat ?? 0;
    public double longitude => lon ?? 0;

    public double getLatitude() => latitude;
    public double getLongitude() => longitude;

    public double getDistance(Location toLocation, string unit) => getDistance(this, toLocation, unit);

    public static double getDistance(Location firstLocation, Location secondLocation, string unit)
    {
        if (firstLocation == null || secondLocation == null) throw new NullPointerException("Argument cannot be null.");
        var radius = (unit ?? "").ToLowerInvariant() switch
        {
            "mi" => 3958.7613,
            "km" => 6371.0088,
            _ => throw new InvalidParameterValueException("Invalid unit for getDistance: " + unit)
        };
        const double rad = global::System.Math.PI / 180;
        var dLat = (secondLocation.latitude - firstLocation.latitude) * rad;
        var dLon = (secondLocation.longitude - firstLocation.longitude) * rad;
        var a = (global::System.Math.Pow(global::System.Math.Sin(dLat / 2), 2)) +
                (global::System.Math.Cos(firstLocation.latitude * rad) * global::System.Math.Cos(secondLocation.latitude * rad) * global::System.Math.Pow(global::System.Math.Sin(dLon / 2), 2));
        return 2 * radius * global::System.Math.Asin(global::System.Math.Min(1, global::System.Math.Sqrt(a)));
    }

    public override bool Equals(object obj) => obj is Location other && other.GetType() == GetType() && other.lat == lat && other.lon == lon;
    public override int GetHashCode() => HashCode.Combine(lat, lon);
    public override string ToString() => $"System.Location[getLatitude={DoubleFormat.Format(latitude)};getLongitude={DoubleFormat.Format(longitude)};]";
}

public class Address : Location
{
    private readonly string streetValue, cityValue, stateValue, postalValue, countryValue, stateCodeValue, countryCodeValue, accuracyValue;

    private Address(Func<string, object> read) : base(Number(read("Latitude")), Number(read("Longitude")))
    {
        streetValue = read("Street")?.ToString();
        cityValue = read("City")?.ToString();
        stateValue = read("State")?.ToString();
        postalValue = read("PostalCode")?.ToString();
        countryValue = read("Country")?.ToString();
        stateCodeValue = read("StateCode")?.ToString();
        countryCodeValue = read("CountryCode")?.ToString();
        accuracyValue = read("GeocodeAccuracy")?.ToString();
    }

    internal Address() : this(_ => null) { }

    internal static new Address FromJson(Map<string, object> json)
    {
        var parts = JsonParts(json);
        return new Address(p => parts.TryGetValue(p, out var v) ? v : null);
    }

    internal override Dictionary<string, object> ToJson()
    {
        var at = base.ToJson();
        var json = new Dictionary<string, object> { ["city"] = cityValue, ["country"] = countryValue };
        if (countryCodeValue != null) json["countryCode"] = countryCodeValue;
        json["geocodeAccuracy"] = accuracyValue;
        json["latitude"] = at["latitude"];
        json["longitude"] = at["longitude"];
        json["postalCode"] = postalValue;
        json["state"] = stateValue;
        if (stateCodeValue != null) json["stateCode"] = stateCodeValue;
        json["street"] = streetValue;
        return json;
    }

    private static double? Number(object value) => value == null ? null : Convert.ToDouble(ApexBoxing.Unbox(value), global::System.Globalization.CultureInfo.InvariantCulture);

    private static readonly string[] Parts = { "Street", "City", "State", "PostalCode", "Country", "StateCode", "CountryCode", "Latitude", "Longitude", "GeocodeAccuracy" };

    public static Address FromRecord(SObject record, string prefix)
    {
        if (record == null) return null;
        if (record.GetStoredField(prefix + "Address") is Map<string, object> json)
        {
            var parts = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
            foreach (var pair in json) parts[pair.Key] = pair.Value;
            return new Address(p => parts.TryGetValue(p, out var v) ? v : null);
        }
        if (!Parts.Any(p => record.GetStoredField(prefix + p) != null)) return null;
        return new Address(p => record.GetStoredField(prefix + p));
    }

    internal static Address Lookup(SObject record, string field)
    {
        var prefixes = record.ApiName switch
        {
            "Account" or "Order" or "Contract" or "Quote" => new[] { "Billing", "Shipping" },
            "Contact" => new[] { "Mailing", "Other" },
            "Lead" or "User" or "Organization" => new[] { "" },
            _ => Array.Empty<string>()
        };
        var prefix = prefixes.FirstOrDefault(p => string.Equals(p + "Address", field, StringComparison.OrdinalIgnoreCase));
        return prefix == null ? null : FromRecord(record, prefix);
    }

    public string street => streetValue;
    public string city => cityValue;
    public string state => stateValue;
    public string postalCode => postalValue;
    public string country => countryValue;
    public string stateCode => stateCodeValue;
    public string countryCode => countryCodeValue;
    public string geocodeAccuracy => accuracyValue;
    public string getStreet() => streetValue;
    public string getCity() => cityValue;
    public string getState() => stateValue;
    public string getPostalCode() => postalValue;
    public string getCountry() => countryValue;
    public string getStateCode() => stateCodeValue;
    public string getCountryCode() => countryCodeValue;
    public string getGeocodeAccuracy() => accuracyValue;

    public override bool Equals(object obj) => base.Equals(obj) && obj.ToString() == ToString();
    public override int GetHashCode() => ToString().GetHashCode();
    public override string ToString() => string.Join(", ", new[] { streetValue, cityValue, stateValue, postalValue, countryValue }.Where(p => p != null));
}
