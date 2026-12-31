namespace Apex.System;

public sealed class ID : IEquatable<ID>
{
    private readonly string value;

    public ID(string value)
    {
        this.value = Normalize(value);
    }

    public static implicit operator ID(string value) => value == null ? null : new ID(value);
    public static implicit operator string(ID id) => id?.value;

    public static ID valueOf(string value) => value == null ? null : new ID(value);
    public static ID valueOf(object value) => value == null ? null : new ID(Convert.ToString(value));

    public SObjectType getSObjectType() => SchemaCatalog.TypeFromId(this);
    public string to15() => value.Length >= 15 ? value.Substring(0, 15) : value;
    public override string ToString() => value;
    public string toString() => value;

    public bool Equals(ID other) => other != null && string.Equals(to15(), other.to15(), StringComparison.OrdinalIgnoreCase);
    public override bool Equals(object obj) => obj is ID other ? Equals(other) : obj is string s && Equals(new ID(s));
    public override int GetHashCode() => StringComparer.OrdinalIgnoreCase.GetHashCode(to15() ?? string.Empty);

    public static bool operator ==(ID left, ID right) => Equals(left, right);
    public static bool operator !=(ID left, ID right) => !Equals(left, right);

    private static string Normalize(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            throw new StringException("Invalid id: " + raw);
        }

        var trimmed = raw.Trim();
        if (trimmed.Length != 15 && trimmed.Length != 18)
        {
            throw new StringException("Invalid id: " + raw);
        }

        return trimmed;
    }
}
