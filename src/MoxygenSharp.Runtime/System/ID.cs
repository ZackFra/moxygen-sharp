namespace Apex.System;

public sealed partial class ID : IEquatable<ID>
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

    public SObjectType getSObjectType() => Wide6DCompat.TypeOf(this);
    public string to15() => value.Length >= 15 ? value.Substring(0, 15) : value;
    private bool shortForm;
    internal ID AsShort() => new ID(value) { shortForm = true };
    public static object Widen(object v) => v is ID { shortForm: true } id ? new ID(id.value) : v;
    public override string ToString() => shortForm ? to15() : value;
    public string toString() => value;

    private string key;
    // Two 18-character Ids that differ only in a non-canonical suffix are distinct.
    private string Key => key ??= value.Length == 18 && !string.Equals(To18(value), value, StringComparison.OrdinalIgnoreCase) ? value : to15();
    public bool Equals(ID other) => other != null && string.Equals(Key, other.Key, StringComparison.OrdinalIgnoreCase);
    public override bool Equals(object obj) => obj is ID other ? Equals(other) : obj is string s && Equals(new ID(s));
    public override int GetHashCode() => StringComparer.OrdinalIgnoreCase.GetHashCode(Key ?? string.Empty);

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

        return trimmed.Length == 15 ? To18(trimmed) : trimmed;
    }

    private static string To18(string id15)
    {
        const string alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ012345";
        var suffix = new char[3];
        for (var block = 0; block < 3; block++)
        {
            var bits = 0;
            for (var i = 0; i < 5; i++)
            {
                var c = id15[block * 5 + i];
                if (c >= 'A' && c <= 'Z')
                {
                    bits |= 1 << i;
                }
            }

            suffix[block] = alphabet[bits];
        }

        return id15 + new string(suffix);
    }
}
