using System.Globalization;
using System.IO;
using System.Xml;
using Apex.SObjects;

namespace Apex.System;

internal static class BusinessHoursSettings
{
    private static readonly object Gate = new();
    private static global::System.Collections.Generic.List<HolidayAssociation> associations;

    public static global::System.Collections.Generic.HashSet<string> BusinessHoursFor(SObject holiday)
    {
        if (holiday == null)
        {
            return null;
        }

        global::System.Collections.Generic.HashSet<string> names = null;
        foreach (var association in Load())
        {
            if (!association.Matches(holiday))
            {
                continue;
            }

            names ??= new global::System.Collections.Generic.HashSet<string>(StringComparer.Ordinal);
            foreach (var name in association.BusinessHoursNames)
            {
                names.Add(name);
            }
        }

        return names;
    }

    private static global::System.Collections.Generic.List<HolidayAssociation> Load()
    {
        lock (Gate)
        {
            if (associations != null)
            {
                return associations;
            }

            var loaded = new global::System.Collections.Generic.List<HolidayAssociation>();
            foreach (var file in FindSettingsFiles())
            {
                loaded.AddRange(Read(file));
            }

            associations = loaded;
            return associations;
        }
    }

    private static global::System.Collections.Generic.List<string> FindSettingsFiles()
    {
        var files = new global::System.Collections.Generic.SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
        {
            var current = new DirectoryInfo(start);
            while (current != null)
            {
                Collect(Path.Combine(current.FullName, "apex"), files);
                Collect(Path.Combine(current.FullName, "settings"), files);
                current = current.Parent;
            }
        }

        return files.ToList();
    }

    private static void Collect(string directory, global::System.Collections.Generic.SortedSet<string> files)
    {
        if (string.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory))
        {
            return;
        }

        try
        {
            foreach (var pattern in new[]
                     {
                         "BusinessHours.settings-meta.xml",
                         "businessHours.settings-meta.xml",
                         "BusinessHours.settings",
                         "businessHours.settings"
                     })
            {
                foreach (var file in Directory.GetFiles(directory, pattern, SearchOption.AllDirectories))
                {
                    files.Add(file);
                }
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    private static global::System.Collections.Generic.List<HolidayAssociation> Read(string path)
    {
        var rows = new global::System.Collections.Generic.List<HolidayAssociation>();
        try
        {
            var document = new XmlDocument();
            document.Load(path);
            var root = document.DocumentElement;
            if (root == null || !string.Equals(root.LocalName, "BusinessHoursSettings", StringComparison.Ordinal))
            {
                return rows;
            }

            foreach (XmlNode node in root.ChildNodes)
            {
                if (node.NodeType != XmlNodeType.Element ||
                    !string.Equals(node.LocalName, "holidays", StringComparison.Ordinal))
                {
                    continue;
                }

                var association = HolidayAssociation.FromXml(node);
                if (association != null)
                {
                    rows.Add(association);
                }
            }
        }
        catch (Exception)
        {
        }

        return rows;
    }

    internal sealed class HolidayAssociation
    {
        public string Name { get; init; }
        public DateTime? ActivityDate { get; init; }
        public bool? IsRecurring { get; init; }
        public string RecurrenceType { get; init; }
        public DateTime? RecurrenceStartDate { get; init; }
        public global::System.Collections.Generic.List<string> BusinessHoursNames { get; init; }

        public static HolidayAssociation FromXml(XmlNode node)
        {
            var name = ChildText(node, "name");
            if (string.IsNullOrWhiteSpace(name))
            {
                return null;
            }

            var hours = new global::System.Collections.Generic.List<string>();
            foreach (XmlNode child in node.ChildNodes)
            {
                if (child.NodeType != XmlNodeType.Element ||
                    !string.Equals(child.LocalName, "businessHours", StringComparison.Ordinal))
                {
                    continue;
                }

                var value = child.InnerText?.Trim();
                if (!string.IsNullOrWhiteSpace(value))
                {
                    hours.Add(value);
                }
            }

            return new HolidayAssociation
            {
                Name = name.Trim(),
                ActivityDate = ParseDate(ChildText(node, "activityDate")),
                IsRecurring = ParseBool(ChildText(node, "isRecurring")),
                RecurrenceType = EmptyToNull(ChildText(node, "recurrenceType")),
                RecurrenceStartDate = ParseDate(ChildText(node, "recurrenceStartDate")),
                BusinessHoursNames = hours
            };
        }

        public bool Matches(SObject holiday)
        {
            var holidayName = holiday.get("Name") as string;
            if (!string.Equals(holidayName, Name, StringComparison.Ordinal))
            {
                return false;
            }

            if (ActivityDate != null && AsDate(holiday.get("ActivityDate")) != ActivityDate)
            {
                return false;
            }

            if (IsRecurring != null)
            {
                var recurring = holiday.get("IsRecurrence") is bool flag && flag;
                if (recurring != IsRecurring.Value)
                {
                    return false;
                }
            }

            if (!string.IsNullOrWhiteSpace(RecurrenceType))
            {
                var type = holiday.get("RecurrenceType") as string;
                if (!string.Equals(type, RecurrenceType, StringComparison.Ordinal))
                {
                    return false;
                }
            }

            if (RecurrenceStartDate != null && AsDate(holiday.get("RecurrenceStartDate")) != RecurrenceStartDate)
            {
                return false;
            }

            return true;
        }

        private static string ChildText(XmlNode node, string name)
        {
            foreach (XmlNode child in node.ChildNodes)
            {
                if (child.NodeType == XmlNodeType.Element &&
                    string.Equals(child.LocalName, name, StringComparison.Ordinal))
                {
                    return child.InnerText;
                }
            }

            return null;
        }

        private static string EmptyToNull(string value) =>
            string.IsNullOrWhiteSpace(value) ? null : value.Trim();

        private static bool? ParseBool(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return null;
            }

            if (bool.TryParse(value.Trim(), out var flag))
            {
                return flag;
            }

            return null;
        }

        private static DateTime? ParseDate(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return null;
            }

            var text = value.Trim();
            if (text.Length >= 10 &&
                DateTime.TryParseExact(text.Substring(0, 10), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day))
            {
                return day.Date;
            }

            return DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var parsed)
                ? parsed.Date
                : null;
        }

        private static DateTime? AsDate(object value)
        {
            if (value is Date date)
            {
                return date.toDateTime().Date;
            }

            if (value is Datetime datetime)
            {
                return datetime.date().toDateTime().Date;
            }

            if (value is DateTime net)
            {
                return net.Date;
            }

            if (value is string text)
            {
                return ParseDate(text);
            }

            return null;
        }
    }
}
