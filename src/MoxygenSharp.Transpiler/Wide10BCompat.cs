using System.Text.RegularExpressions;
using System.Xml.Linq;
using Apex.System;
using Field = Apex.System.StandardCatalog.Field;

namespace MoxygenSharp.Transpiler;

internal static partial class CatalogSchemaSupport
{
    // Account fields that Health Cloud and other industry clouds add.
    private static readonly (string Field, string Type)[] IndustryAccountFields =
    {
        ("IsActive", "BOOLEAN"), ("SourceSystemIdentifier", "STRING"), ("SourceSystemModifiedDate", "DATETIME"),
        ("EffectiveDate", "DATETIME"), ("EndDate", "DATETIME"), ("PersonMaritalStatus", "PICKLIST"),
        ("PersonDeceasedDate", "DATETIME"), ("PersonSequenceInMultipleBirth", "INTEGER"),
        ("MiddleName", "STRING"), ("Suffix", "STRING"), ("PersonGender", "PICKLIST"),
    };

    private static readonly Regex AccountQuery = new(@"\bselect\b([^;\[\]{}']*?)\bfrom\s+Account\b([^;\[\]']*)", I | RegexOptions.Compiled);
    private static readonly Regex AccountPath = new(@"(?<![\w.])(?:Schema\.)?Account\.(\w+)", I | RegexOptions.Compiled);
    private static readonly Regex AccountNew = new(@"\bnew\s+Account\s*\(([^;]*?)\)\s*[;,)]", I | RegexOptions.Compiled);
    private static readonly Regex NamedArg = new(@"(?:^|,)\s*(\w+)\s*=", RegexOptions.Compiled);
    private static readonly Regex RecordPath = new(@"(?<![\w.$])(\$?\w+)\.(\w+)", RegexOptions.Compiled);

    // Generic child relationships that the catalog leaves out of every object.
    private static readonly (string Name, string Target, string Field)[] SharedChildren =
    {
        ("OpenActivities", "OpenActivity", "WhatId"), ("ActivityHistories", "ActivityHistory", "WhatId"),
        ("NotesAndAttachments", "NoteAndAttachment", "ParentId"), ("CombinedAttachments", "CombinedAttachment", "ParentId"),
        ("AttachedContentDocuments", "AttachedContentDocument", "LinkedEntityId"), ("AttachedContentNotes", "AttachedContentNote", "LinkedEntityId"),
    };

    private static readonly HashSet<string> ActivityParents = new("Account Contact Lead Opportunity Case Campaign Contract Asset Order".Split(' '), IC);

    private static void AddIndustryFields(IReadOnlyList<string> roots, IReadOnlyList<string> sources)
    {
        var used = new HashSet<string>(IC);
        foreach (var s in sources)
        {
            if (s == null || !s.Contains("Account", StringComparison.OrdinalIgnoreCase)) continue;
            if (!IndustryAccountFields.Any(f => s.Contains(f.Field, StringComparison.OrdinalIgnoreCase))) continue;
            foreach (Match m in AccountQuery.Matches(s))
                foreach (Match w in Regex.Matches(m.Groups[1].Value + " " + m.Groups[2].Value, @"(?<![\w.:])\w+")) used.Add(w.Value);
            foreach (Match m in AccountPath.Matches(s)) used.Add(m.Groups[1].Value);
            foreach (Match m in AccountNew.Matches(s))
                foreach (Match w in NamedArg.Matches(m.Groups[1].Value)) used.Add(w.Groups[1].Value);
        }

        foreach (var file in roots.Where(Directory.Exists).SelectMany(r => Directory.EnumerateFiles(r, "*.flow*", SearchOption.AllDirectories)).Distinct())
        {
            if (!file.EndsWith(".flow-meta.xml", StringComparison.OrdinalIgnoreCase) && !file.EndsWith(".flow", StringComparison.OrdinalIgnoreCase)) continue;
            XElement root;
            root = Xml(file);
            if (root == null) continue;
            static string Child(XElement e, string n) => e.Elements().FirstOrDefault(c => c.Name.LocalName == n)?.Value.Trim();
            var start = root.Elements().FirstOrDefault(e => e.Name.LocalName == "start");
            var owner = start == null ? null : Child(start, "object");
            var holders = new HashSet<string>(IC);
            if (IC.Equals(owner, "Account")) { holders.Add("$Record"); holders.Add("$Record__Prior"); }
            foreach (var e in root.Elements())
                if (IC.Equals(Child(e, "object") ?? Child(e, "objectType"), "Account") && Child(e, "name") is { } holder) holders.Add(holder);
            if (holders.Count > 0)
                foreach (Match m in root.Descendants().Where(e => !e.HasElements).SelectMany(e => RecordPath.Matches(e.Value).Cast<Match>()))
                    if (holders.Contains(m.Groups[1].Value)) used.Add(m.Groups[2].Value);
            foreach (var e in root.Elements())
                if (IC.Equals(Child(e, "object"), "Account"))
                    foreach (var f in e.Descendants().Select(c => Child(c, "field") ?? (c.Name.LocalName == "queriedFields" ? c.Value.Trim() : null)))
                        if (!string.IsNullOrEmpty(f)) used.Add(f);
        }

        foreach (var (f, t) in IndustryAccountFields)
        {
            if (!used.Contains(f)) continue;
            // Metadata may have inferred the field already, which alone does not register it.
            Put(Overlay("Account"), new Field { Name = f, Type = t }, false);
            project.CodeAccessed.Add(f);
            project.Accessed.Add(f);
            Select("Account");
        }

        sharedUsed = SharedChildren.Where(c => sources.Any(s => s != null && s.Contains(c.Name, StringComparison.OrdinalIgnoreCase))).ToArray();
        foreach (var c in sharedUsed) { project.Subqueries.Add(c.Name); Select(c.Target); }
    }

    private static (string Name, string Target, string Field)[] sharedUsed = Array.Empty<(string, string, string)>();

    private static IEnumerable<StandardCatalog.Child> ChildrenOf(Obj o)
    {
        if (sharedUsed.Length == 0 || !ActivityParents.Contains(o.Name)) return o.Entry.Children;
        var person = o.Name is "Contact" or "Lead";
        return o.Entry.Children.Concat(sharedUsed.Where(c => !o.Entry.Children.Any(x => IC.Equals(x.Name, c.Name)))
            .Select(c => new StandardCatalog.Child(c.Name, c.Target, person && c.Field == "WhatId" ? "WhoId" : c.Field, false)));
    }
}
