using System.Text.RegularExpressions;
using Apex.System;

namespace MoxygenSharp.Transpiler;

internal static partial class CatalogSchemaSupport
{
    private static readonly Regex AccessUse = new(@"\bUserRecordAccess\s*\.\s*(?:Has\w+Access|MaxAccessLevel|RecordId)\b", I | RegexOptions.Compiled);
    private static bool accessUsed;

    internal static bool AccessUsed => project != null && accessUsed;

    private static void FindAccessUse(IReadOnlyList<string> sources) =>
        accessUsed = sources.Any(s => s != null && s.Contains("UserRecordAccess", StringComparison.OrdinalIgnoreCase) && AccessUse.IsMatch(s));

    private static void AddAccessMember(Obj o)
    {
        if (!accessUsed || o.Name.Contains("__") || o.Name is "UserRecordAccess" or "User" or "Group" || o.Name.EndsWith("ChangeEvent") || o.Name.EndsWith("History") || HasMember(o, "UserRecordAccess")) return;
        if (!project.Mentioned.Contains(o.Name)) return;
        o.Members.TryAdd("UserRecordAccess", new Member("UserRecordAccess", "UserRecordAccess", StandardMemberKind.Parent, "UserRecordAccess", "UserRecordAccess", null));
    }
}

public static partial class CustomObjectSupport
{
    private static readonly Regex HistoryChildUse = new(@"(?:\bfrom|\.)\s*Histories\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    // `(SELECT Id FROM Histories) FROM X__c` needs X__History even when nothing names it.
    private static void AddQueriedHistories(List<CustomObject> objects, IEnumerable<string> sources, ISet<string> stems)
    {
        foreach (var src in sources)
        {
            if (src == null || !src.Contains("Histories", StringComparison.OrdinalIgnoreCase) || !HistoryChildUse.IsMatch(src)) continue;
            foreach (var o in objects)
                if (o.Name.EndsWith("__c", StringComparison.OrdinalIgnoreCase) && src.Contains(o.Name, StringComparison.OrdinalIgnoreCase)) stems.Add(o.Name[..^3]);
        }
    }

    internal static string AccessMember(CustomObject custom) =>
        CatalogSchemaSupport.AccessUsed && custom.Name.EndsWith("__c", StringComparison.OrdinalIgnoreCase)
            ? "    public global::Apex.SObjects.UserRecordAccess UserRecordAccess => getSObject(\"UserRecordAccess\") as global::Apex.SObjects.UserRecordAccess;\n" : "";
}
