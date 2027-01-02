namespace Apex.System;

public partial class UUID
{
    // Java's UUID.fromString parses each group with Long.parseLong(group, 16).
    private static ulong Group(string part)
    {
        if (part.Length == 0) throw new IllegalArgumentException("");
        var start = part[0] is '+' or '-' ? 1 : 0;
        if (start == part.Length) throw new IllegalArgumentException($"Error at index {start} in: \"{part}\"");
        long result = 0;
        for (var i = start; i < part.Length; i++)
        {
            if (!Uri.IsHexDigit(part[i]) || result > long.MaxValue / 16) throw new IllegalArgumentException($"Error at index {i} in: \"{part}\"");
            result = result * 16 + Uri.FromHex(part[i]);
        }
        return unchecked((ulong)(part[0] == '-' ? -result : result));
    }
}

public partial class Location
{
    private static Location Checked(double? latitude, double? longitude)
    {
        if (latitude == null && longitude == null) return new Location(null, null);
        if (latitude == null) throw new UnexpectedException("Latitude value is missing");
        if (longitude == null) throw new UnexpectedException("Longitude value is missing");
        if (latitude < -90 || latitude > 90) throw new UnexpectedException("Latitude outside valid range. Should be between -90 and 90.");
        if (longitude < -180 || longitude > 180) throw new UnexpectedException("Longitude outside valid range. Should be between -180 and 180.");
        return new Location(latitude, longitude);
    }

    private static double Radius(Location a, Location b, string unit)
    {
        Wide9MCompat.Arg(a, 1);
        Wide9MCompat.Arg(b, 2);
        return Wide9MCompat.Arg(unit, 3).ToLowerInvariant() switch
        {
            "mi" => 3958.761,
            "km" => 6371.009,
            _ => throw new UnexpectedException("Invalid distance unit specified")
        };
    }

    private protected static string Coord(double? v) => v == null ? "null" : DoubleFormat.Format(v.Value);
}

public partial class Address
{
    public override string ToString() => "System.Address[" + string.Concat(new[]
    {
        ("getCity", cityValue), ("getCountry", countryValue), ("getCountryCode", countryCodeValue), ("getGeocodeAccuracy", accuracyValue),
        ("getPostalCode", postalValue), ("getState", stateValue), ("getStateCode", stateCodeValue), ("getStreet", streetValue)
    }.Select(p => p.Item1 + "=" + (p.Item2 ?? "null") + ";")) + "]";
}

public static partial class JSON
{
    private static JSONException UnsupportedWide18C(object value) =>
        new("Type unsupported in JSON: " + (value is TimeZone ? "sun.util.calendar.ZoneInfo" : "isolates.java.apex.JavaStubHolder"));
}

public static partial class Compression
{
    public partial class ZipEntry
    {
        public override string ToString() => name;
    }

    public partial class ZipWriter
    {
        private static byte[] Bytes(string entryName, Blob data) =>
            string.IsNullOrEmpty(entryName) ? throw new ZipException("Entry name empty") : data?.bytes() ?? Array.Empty<byte>();
    }
}
