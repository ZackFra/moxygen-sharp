namespace Apex.System;

public sealed class ProfileRecordTypeVisibility
{
    public string ObjectName { get; init; }
    public string DeveloperName { get; init; }
    public bool Visible { get; init; }
    public bool Default { get; init; }
    public bool PersonAccountDefault { get; init; }
}

public static class ProfileRecordTypeCatalog
{
    private static readonly object Gate = new();
    private static readonly Dictionary<string, ProfileRecordTypeVisibility> Rows =
        new(StringComparer.OrdinalIgnoreCase);
    private static bool loaded;

    public static bool Loaded
    {
        get
        {
            lock (Gate)
            {
                return loaded;
            }
        }
    }

    public static void Reset()
    {
        lock (Gate)
        {
            Rows.Clear();
            loaded = false;
        }
    }

    public static void MarkLoaded()
    {
        lock (Gate)
        {
            loaded = true;
        }
    }

    public static void Register(
        string objectName,
        string developerName,
        bool visible,
        bool isDefault,
        bool personAccountDefault)
    {
        if (string.IsNullOrWhiteSpace(objectName) || string.IsNullOrWhiteSpace(developerName))
        {
            return;
        }

        var name = NormalizeDeveloperName(developerName);
        lock (Gate)
        {
            loaded = true;
            Rows[Key(objectName, name)] = new ProfileRecordTypeVisibility
            {
                ObjectName = objectName,
                DeveloperName = name,
                Visible = visible,
                Default = isDefault,
                PersonAccountDefault = personAccountDefault
            };
        }
    }

    public static bool HasAssignmentsFor(string objectName)
    {
        if (string.IsNullOrWhiteSpace(objectName))
        {
            return false;
        }

        lock (Gate)
        {
            foreach (var row in Rows.Values)
            {
                if (string.Equals(row.ObjectName, objectName, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
        }

        return false;
    }

    public static bool IsVisible(string objectName, string developerName)
    {
        return TryGet(objectName, developerName, out var row) && row.Visible;
    }

    public static bool IsDefault(string objectName, string developerName)
    {
        var name = NormalizeDeveloperName(developerName);
        lock (Gate)
        {
            ProfileRecordTypeVisibility marked = null;
            foreach (var row in Rows.Values)
            {
                if (!string.Equals(row.ObjectName, objectName, StringComparison.OrdinalIgnoreCase) || !row.Default)
                {
                    continue;
                }

                marked = row;
                break;
            }

            if (marked != null)
            {
                return string.Equals(marked.DeveloperName, name, StringComparison.OrdinalIgnoreCase);
            }
        }

        return string.Equals(name, "Master", StringComparison.OrdinalIgnoreCase);
    }

    public static string NormalizeDeveloperName(string developerName)
    {
        if (string.IsNullOrWhiteSpace(developerName))
        {
            return developerName;
        }

        var name = developerName.Trim();
        if (string.Equals(name, "--Master--", StringComparison.OrdinalIgnoreCase)
            || string.Equals(name, "Master", StringComparison.OrdinalIgnoreCase))
        {
            return "Master";
        }

        return name;
    }

    private static bool TryGet(string objectName, string developerName, out ProfileRecordTypeVisibility row)
    {
        lock (Gate)
        {
            return Rows.TryGetValue(Key(objectName, NormalizeDeveloperName(developerName)), out row);
        }
    }

    private static string Key(string objectName, string developerName) =>
        (objectName ?? string.Empty) + "." + (developerName ?? string.Empty);
}
