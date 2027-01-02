namespace Apex.ApexSharp.StrictExtensions
{
// An Id accepts the instance methods of String.
public static class IdStringExtensions
{
    public static string trim(this global::Apex.System.ID id) => StrictStringExtensions.trim((string)id);
    public static string toLowerCase(this global::Apex.System.ID id) => StrictStringExtensions.toLowerCase((string)id);
    public static string toUpperCase(this global::Apex.System.ID id) => StrictStringExtensions.toUpperCase((string)id);
    public static bool contains(this global::Apex.System.ID id, string other) => StrictStringExtensions.contains((string)id, other);
    public static bool containsIgnoreCase(this global::Apex.System.ID id, string other) => StrictStringExtensions.containsIgnoreCase((string)id, other);
    public static bool startsWith(this global::Apex.System.ID id, string other) => StrictStringExtensions.startsWith((string)id, other);
    public static bool endsWith(this global::Apex.System.ID id, string other) => StrictStringExtensions.endsWith((string)id, other);
    public static bool equalsIgnoreCase(this global::Apex.System.ID id, string other) => StrictStringExtensions.equalsIgnoreCase((string)id, other);
    public static int length(this global::Apex.System.ID id) => StrictStringExtensions.length((string)id);
    public static string substring(this global::Apex.System.ID id, int start) => StrictStringExtensions.substring((string)id, start);
    public static string substring(this global::Apex.System.ID id, int start, int end) => StrictStringExtensions.substring((string)id, start, end);
    public static string subString(this global::Apex.System.ID id, int start) => StrictStringExtensions.subString((string)id, start);
    public static string subString(this global::Apex.System.ID id, int start, int end) => StrictStringExtensions.subString((string)id, start, end);
    public static bool isAlpha(this global::Apex.System.ID id) => StrictStringExtensions.isAlpha((string)id);
    public static bool isAlphanumeric(this global::Apex.System.ID id) => StrictStringExtensions.isAlphanumeric((string)id);
    public static bool isNumeric(this global::Apex.System.ID id) => StrictStringExtensions.isNumeric((string)id);
    public static bool isWhitespace(this global::Apex.System.ID id) => StrictStringExtensions.isWhitespace((string)id);
    public static int indexOf(this global::Apex.System.ID id, string other) => StrictStringExtensions.indexOf((string)id, other);
    public static int indexOf(this global::Apex.System.ID id, string other, int start) => StrictStringExtensions.indexOf((string)id, other, start);
    public static int indexOfIgnoreCase(this global::Apex.System.ID id, string other) => StrictStringExtensions.indexOfIgnoreCase((string)id, other);
    public static int indexOfIgnoreCase(this global::Apex.System.ID id, string other, int start) => StrictStringExtensions.indexOfIgnoreCase((string)id, other, start);
    public static int lastIndexOf(this global::Apex.System.ID id, string other) => StrictStringExtensions.lastIndexOf((string)id, other);
    public static int lastIndexOf(this global::Apex.System.ID id, string other, int start) => StrictStringExtensions.lastIndexOf((string)id, other, start);
    public static int lastIndexOfIgnoreCase(this global::Apex.System.ID id, string other) => StrictStringExtensions.lastIndexOfIgnoreCase((string)id, other);
    public static int lastIndexOfIgnoreCase(this global::Apex.System.ID id, string other, int start) => StrictStringExtensions.lastIndexOfIgnoreCase((string)id, other, start);
    public static string replace(this global::Apex.System.ID id, string oldValue, string newValue) => StrictStringExtensions.replace((string)id, oldValue, newValue);
    public static string replaceAll(this global::Apex.System.ID id, string pattern, string replacement) => StrictStringExtensions.replaceAll((string)id, pattern, replacement);
    public static string replaceFirst(this global::Apex.System.ID id, string pattern, string replacement) => StrictStringExtensions.replaceFirst((string)id, pattern, replacement);
    public static global::Apex.System.List<string> split(this global::Apex.System.ID id, string pattern) => StrictStringExtensions.split((string)id, pattern);
    public static global::Apex.System.List<string> split(this global::Apex.System.ID id, string pattern, int limit) => StrictStringExtensions.split((string)id, pattern, limit);
    public static string left(this global::Apex.System.ID id, int length) => StrictStringExtensions.left((string)id, length);
    public static string right(this global::Apex.System.ID id, int length) => StrictStringExtensions.right((string)id, length);
    public static string substringAfter(this global::Apex.System.ID id, string token) => StrictStringExtensions.substringAfter((string)id, token);
    public static string substringBefore(this global::Apex.System.ID id, string token) => StrictStringExtensions.substringBefore((string)id, token);
    public static string substringAfterLast(this global::Apex.System.ID id, string token) => StrictStringExtensions.substringAfterLast((string)id, token);
    public static string substringBeforeLast(this global::Apex.System.ID id, string token) => StrictStringExtensions.substringBeforeLast((string)id, token);
    public static bool isEmpty(this global::Apex.System.ID id) => StrictStringExtensions.isEmpty((string)id);
    public static bool isNotEmpty(this global::Apex.System.ID id) => StrictStringExtensions.isNotEmpty((string)id);
    public static string deleteWhitespace(this global::Apex.System.ID id) => StrictStringExtensions.deleteWhitespace((string)id);
    public static string normalizeSpace(this global::Apex.System.ID id) => StrictStringExtensions.normalizeSpace((string)id);
    public static string capitalize(this global::Apex.System.ID id) => StrictStringExtensions.capitalize((string)id);
    public static string remove(this global::Apex.System.ID id, string token) => StrictStringExtensions.remove((string)id, token);
    public static string removeStart(this global::Apex.System.ID id, string token) => StrictStringExtensions.removeStart((string)id, token);
    public static string removeEnd(this global::Apex.System.ID id, string token) => StrictStringExtensions.removeEnd((string)id, token);
    public static string abbreviate(this global::Apex.System.ID id, int max) => StrictStringExtensions.abbreviate((string)id, max);
    public static int compareTo(this global::Apex.System.ID id, string other) => StrictStringExtensions.compareTo((string)id, other);
    public static int compareToIgnoreCase(this global::Apex.System.ID id, string other) => StrictStringExtensions.compareToIgnoreCase((string)id, other);
    public static string leftPad(this global::Apex.System.ID id, int length) => StrictStringExtensions.leftPad((string)id, length);
    public static string leftPad(this global::Apex.System.ID id, int length, string pad) => StrictStringExtensions.leftPad((string)id, length, pad);
    public static string escapeHtml4(this global::Apex.System.ID id) => StrictStringExtensions.escapeHtml4((string)id);
    public static string escapeHtml3(this global::Apex.System.ID id) => StrictStringExtensions.escapeHtml3((string)id);
    public static string unescapeHtml4(this global::Apex.System.ID id) => StrictStringExtensions.unescapeHtml4((string)id);
    public static string unescapeHtml3(this global::Apex.System.ID id) => StrictStringExtensions.unescapeHtml3((string)id);
    public static string escapeXml(this global::Apex.System.ID id) => StrictStringExtensions.escapeXml((string)id);
    public static string unescapeXml(this global::Apex.System.ID id) => StrictStringExtensions.unescapeXml((string)id);
    public static string escapeCsv(this global::Apex.System.ID id) => StrictStringExtensions.escapeCsv((string)id);
    public static string unescapeCsv(this global::Apex.System.ID id) => StrictStringExtensions.unescapeCsv((string)id);
    public static string escapeEcmaScript(this global::Apex.System.ID id) => StrictStringExtensions.escapeEcmaScript((string)id);
    public static int countMatches(this global::Apex.System.ID id, string token) => StrictStringExtensions.countMatches((string)id, token);
    public static bool startsWithIgnoreCase(this global::Apex.System.ID id, string prefix) => StrictStringExtensions.startsWithIgnoreCase((string)id, prefix);
    public static bool endsWithIgnoreCase(this global::Apex.System.ID id, string suffix) => StrictStringExtensions.endsWithIgnoreCase((string)id, suffix);
    public static string reverse(this global::Apex.System.ID id) => StrictStringExtensions.reverse((string)id);
    public static string repeat(this global::Apex.System.ID id, int count) => StrictStringExtensions.repeat((string)id, count);
    public static string uncapitalize(this global::Apex.System.ID id) => StrictStringExtensions.uncapitalize((string)id);
    public static string swapCase(this global::Apex.System.ID id) => StrictStringExtensions.swapCase((string)id);
    public static bool isAllLowerCase(this global::Apex.System.ID id) => StrictStringExtensions.isAllLowerCase((string)id);
    public static bool isAllUpperCase(this global::Apex.System.ID id) => StrictStringExtensions.isAllUpperCase((string)id);
    public static string stripHtmlTags(this global::Apex.System.ID id) => StrictStringExtensions.stripHtmlTags((string)id);
    public static string substringBetween(this global::Apex.System.ID id, string open, string close) => StrictStringExtensions.substringBetween((string)id, open, close);
    public static string substringBetween(this global::Apex.System.ID id, string token) => StrictStringExtensions.substringBetween((string)id, token);
    public static string difference(this global::Apex.System.ID id, string other) => StrictStringExtensions.difference((string)id, other);
    public static int charAt(this global::Apex.System.ID id, int index) => StrictStringExtensions.charAt((string)id, index);
    public static string center(this global::Apex.System.ID id, int size) => StrictStringExtensions.center((string)id, size);
    public static string center(this global::Apex.System.ID id, int size, string pad) => StrictStringExtensions.center((string)id, size, pad);
    public static string mid(this global::Apex.System.ID id, int start, int length) => StrictStringExtensions.mid((string)id, start, length);
    public static bool containsAny(this global::Apex.System.ID id, string chars) => StrictStringExtensions.containsAny((string)id, chars);
    public static bool containsNone(this global::Apex.System.ID id, string chars) => StrictStringExtensions.containsNone((string)id, chars);
    public static bool containsOnly(this global::Apex.System.ID id, string chars) => StrictStringExtensions.containsOnly((string)id, chars);
    public static bool containsWhitespace(this global::Apex.System.ID id) => StrictStringExtensions.containsWhitespace((string)id);
    public static global::Apex.System.List<int> getChars(this global::Apex.System.ID id) => StrictStringExtensions.getChars((string)id);
    public static int codePointAt(this global::Apex.System.ID id, int index) => StrictStringExtensions.codePointAt((string)id, index);
    public static int codePointBefore(this global::Apex.System.ID id, int index) => StrictStringExtensions.codePointBefore((string)id, index);
    public static int codePointCount(this global::Apex.System.ID id, int start, int end) => StrictStringExtensions.codePointCount((string)id, start, end);
    public static int getLevenshteinDistance(this global::Apex.System.ID id, string other) => StrictStringExtensions.getLevenshteinDistance((string)id, other);
    public static string escapeJava(this global::Apex.System.ID id) => StrictStringExtensions.escapeJava((string)id);
    public static string unescapeJava(this global::Apex.System.ID id) => StrictStringExtensions.unescapeJava((string)id);
    public static string escapeUnicode(this global::Apex.System.ID id) => StrictStringExtensions.escapeUnicode((string)id);
    public static string unescapeUnicode(this global::Apex.System.ID id) => StrictStringExtensions.unescapeUnicode((string)id);
    public static string abbreviate(this global::Apex.System.ID id, int maxWidth, int offset) => global::Apex.System.StdlibStringExtensions.abbreviate((string)id, maxWidth, offset);
    public static int indexOfAny(this global::Apex.System.ID id, string chars) => global::Apex.System.StdlibStringExtensions.indexOfAny((string)id, chars);
    public static int indexOfAnyBut(this global::Apex.System.ID id, string chars) => global::Apex.System.StdlibStringExtensions.indexOfAnyBut((string)id, chars);
    public static int indexOfChar(this global::Apex.System.ID id, int ch) => global::Apex.System.StdlibStringExtensions.indexOfChar((string)id, ch);
    public static int indexOfChar(this global::Apex.System.ID id, int ch, int start) => global::Apex.System.StdlibStringExtensions.indexOfChar((string)id, ch, start);
    public static int indexOfDifference(this global::Apex.System.ID id, string other) => global::Apex.System.StdlibStringExtensions.indexOfDifference((string)id, other);
    public static int lastIndexOfChar(this global::Apex.System.ID id, int ch) => global::Apex.System.StdlibStringExtensions.lastIndexOfChar((string)id, ch);
    public static int lastIndexOfChar(this global::Apex.System.ID id, int ch, int end) => global::Apex.System.StdlibStringExtensions.lastIndexOfChar((string)id, ch, end);
    public static bool isAlphaSpace(this global::Apex.System.ID id) => global::Apex.System.StdlibStringExtensions.isAlphaSpace((string)id);
    public static bool isAlphanumericSpace(this global::Apex.System.ID id) => global::Apex.System.StdlibStringExtensions.isAlphanumericSpace((string)id);
    public static bool isNumericSpace(this global::Apex.System.ID id) => global::Apex.System.StdlibStringExtensions.isNumericSpace((string)id);
    public static bool isAsciiPrintable(this global::Apex.System.ID id) => global::Apex.System.StdlibStringExtensions.isAsciiPrintable((string)id);
    public static int offsetByCodePoints(this global::Apex.System.ID id, int index, int offset) => global::Apex.System.StdlibStringExtensions.offsetByCodePoints((string)id, index, offset);
    public static string overlay(this global::Apex.System.ID id, string overlay, int start, int end) => global::Apex.System.StdlibStringExtensions.overlay((string)id, overlay, start, end);
    public static string removeStartIgnoreCase(this global::Apex.System.ID id, string remove) => global::Apex.System.StdlibStringExtensions.removeStartIgnoreCase((string)id, remove);
    public static string removeEndIgnoreCase(this global::Apex.System.ID id, string remove) => global::Apex.System.StdlibStringExtensions.removeEndIgnoreCase((string)id, remove);
    public static string repeat(this global::Apex.System.ID id, string separator, int count) => global::Apex.System.StdlibStringExtensions.repeat((string)id, separator, count);
    public static string replaceOnce(this global::Apex.System.ID id, string target, string replacement) => global::Apex.System.StdlibStringExtensions.replaceOnce((string)id, target, replacement);
    public static global::Apex.System.List<string> splitByCharacterType(this global::Apex.System.ID id) => global::Apex.System.StdlibStringExtensions.splitByCharacterType((string)id);
    public static global::Apex.System.List<string> splitByCharacterTypeCamelCase(this global::Apex.System.ID id) => global::Apex.System.StdlibStringExtensions.splitByCharacterTypeCamelCase((string)id);
    public static string toLowerCase(this global::Apex.System.ID id, string locale) => global::Apex.System.StdlibStringExtensions.toLowerCase((string)id, locale);
    public static string toUpperCase(this global::Apex.System.ID id, string locale) => global::Apex.System.StdlibStringExtensions.toUpperCase((string)id, locale);
    public static string unescapeEcmaScript(this global::Apex.System.ID id) => global::Apex.System.StdlibStringExtensions.unescapeEcmaScript((string)id);
    public static int getLevenshteinDistance(this global::Apex.System.ID id, string other, int threshold) => global::Apex.System.StdlibStringExtensions.getLevenshteinDistance((string)id, other, threshold);
}
}

namespace Apex.System
{
// Hostnames of the local org, derived from Url.getOrgDomainUrl().
public static class DomainCreator
{
    private const string Org = "moxygen-sharp";
    private static string Pkg(string packageName) => string.IsNullOrEmpty(packageName) ? "c" : packageName.ToLowerInvariant();

    public static string getOrgMyDomainHostname() => "moxygen-sharp.my.salesforce.com";
    public static string getLightningHostname() => Org + ".lightning.force.com";
    public static string getVisualforceHostname(string packageName) => Org + "--" + Pkg(packageName) + ".vf.force.com";
    public static string getContentHostname() => Org + ".file.force.com";
    public static string getExperienceCloudSitesHostname() => Org + ".my.site.com";
    public static string getSalesforceSitesHostname() => Org + ".my.salesforce-sites.com";
    public static string getExperienceCloudSitesBuilderHostname() => Org + ".builder.salesforce-experience.com";
    public static string getExperienceCloudSitesLivePreviewHostname() => Org + ".live-preview.salesforce-experience.com";
    public static string getExperienceCloudSitesPreviewHostname() => Org + ".preview.salesforce-experience.com";
    public static string getSetupHostname() => Org + ".my.salesforce-setup.com";
    public static string getLightningContainerComponentHostname(string packageName) => Org + "--" + Pkg(packageName) + ".container.force.com";
}
}

namespace Apex.System
{
    using global::System;
    using global::System.Collections.Generic;
    using global::System.Globalization;
    using global::System.Text;
    using global::System.Text.RegularExpressions;

    internal static partial class JavaRegexClasses
    {
        private static readonly Regex CodePoint = new(@"\G\\x\{([0-9a-fA-F]{1,6})\}(?:-\\x\{([0-9a-fA-F]{1,6})\})?");

        private static string Unit(int c) => @"\u" + c.ToString("X4");
        private static int High(int c) => 0xD800 + ((c - 0x10000) >> 10);
        private static int Low(int c) => 0xDC00 + ((c - 0x10000) & 0x3FF);

        private static string Pairs(int lo, int hi)
        {
            var parts = new List<string>();
            while (lo <= hi)
            {
                var blockEnd = global::System.Math.Min(hi, (lo & ~0x3FF) | 0x3FF);
                if (Low(lo) == 0xDC00 && Low(blockEnd) == 0xDFFF)
                {
                    var last = hi - (Low(hi) == 0xDFFF ? 0 : Low(hi) - 0xDC00 + 1);
                    parts.Add($"[{Unit(High(lo))}-{Unit(High(last))}][\\uDC00-\\uDFFF]");
                    lo = last + 1;
                    continue;
                }
                parts.Add($"{Unit(High(lo))}[{Unit(Low(lo))}-{Unit(Low(blockEnd))}]");
                lo = blockEnd + 1;
            }
            return string.Join("|", parts);
        }

        private static string Range(int lo, int hi) => lo == hi ? Unit(lo) : Unit(lo) + "-" + Unit(hi);

        // Java \x{h...h} escapes, including supplementary code points.
        private static string TranslateCodePoints(string pattern)
        {
            if (pattern == null || !pattern.Contains(@"\x{")) return pattern;
            var sb = new StringBuilder(pattern.Length + 32);
            for (var i = 0; i < pattern.Length; i++)
            {
                var c = pattern[i];
                if (c == '\\' && i + 1 < pattern.Length)
                {
                    if (TryRead(pattern, i, false, out var lo, out _, out var len))
                    {
                        sb.Append(lo > 0xFFFF ? "(?:" + Pairs(lo, lo) + ")" : Unit(lo));
                        i += len - 1;
                    }
                    else { sb.Append(c).Append(pattern[++i]); }
                    continue;
                }
                if (c != '[') { sb.Append(c); continue; }

                var body = new StringBuilder();
                var astral = new List<string>();
                var j = i + 1;
                var negated = j < pattern.Length && pattern[j] == '^';
                if (negated) j++;
                var start = j;
                for (; j < pattern.Length && (pattern[j] != ']' || j == start); j++)
                {
                    if (pattern[j] == '\\' && j + 1 < pattern.Length)
                    {
                        if (TryRead(pattern, j, true, out var lo, out var hi, out var len))
                        {
                            if (lo <= 0xFFFF) body.Append(Range(lo, global::System.Math.Min(hi, 0xFFFF)));
                            if (hi > 0xFFFF) astral.Add(Pairs(global::System.Math.Max(lo, 0x10000), hi));
                            j += len - 1;
                        }
                        else { body.Append(pattern[j]).Append(pattern[++j]); }
                        continue;
                    }
                    body.Append(pattern[j]);
                }
                if (j >= pattern.Length) { sb.Append(pattern, i, pattern.Length - i); break; }
                i = j;
                var bmp = body.Length > 0 ? "[" + (negated ? "^" : "") + body + "]" : null;
                if (astral.Count == 0) { sb.Append(bmp); continue; }
                var pairs = string.Join("|", astral);
                if (negated) sb.Append("(?:(?!").Append(pairs).Append(')').Append(bmp ?? ".").Append(')');
                else sb.Append("(?:").Append(pairs).Append(bmp == null ? "" : "|" + bmp).Append(')');
            }
            return sb.ToString();
        }

        private static bool TryRead(string pattern, int i, bool range, out int lo, out int hi, out int len)
        {
            lo = hi = len = 0;
            var m = CodePoint.Match(pattern, i);
            if (!m.Success) return false;
            lo = hi = int.Parse(m.Groups[1].Value, NumberStyles.HexNumber);
            len = m.Groups[1].Length + 4;
            if (range && m.Groups[2].Success)
            {
                hi = int.Parse(m.Groups[2].Value, NumberStyles.HexNumber);
                len = m.Length;
            }
            return lo <= hi && hi <= 0x10FFFF;
        }
    }
}

namespace Apex.System
{
    public static partial class Auth
    {
        public static partial class SessionManagement
        {
            public static PageReference finishLoginFlow() => new("/home/home.jsp");
            public static PageReference finishLoginFlow(string startUrl) => new(startUrl ?? "/home/home.jsp");
        }
    }
}

namespace Apex.System
{
    public partial class SObject
    {
        // Stored checkboxes are never null.
        private static void DefaultQueriedFlags(string[] names, List<SObject> rows)
        {
            foreach (var name in names)
            {
                if (string.Equals(name, "UserType", global::System.StringComparison.OrdinalIgnoreCase) && rows[0].ApiName == "User")
                    foreach (var row in rows) if (row != null && row.GetStoredField("UserType") == null) row.PutInternal("UserType", "Standard");
                if (string.Equals(name, "UsesStartDateAsFiscalYearName", global::System.StringComparison.OrdinalIgnoreCase) && rows[0].ApiName == "Organization")
                    foreach (var row in rows) if (row != null && row.GetStoredField("UsesStartDateAsFiscalYearName") == null) row.PutInternal("UsesStartDateAsFiscalYearName", false);
                if (!string.Equals(name, "DoNotCall", global::System.StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(name, "HasOptedOutOfEmail", global::System.StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(name, "HasOptedOutOfFax", global::System.StringComparison.OrdinalIgnoreCase)) continue;
                var field = FormulaRuntime.FlowField(rows[0].ApiName, name);
                if (field == null || field.getType() != DisplayType.BOOLEAN) continue;
                foreach (var row in rows)
                    if (row != null && row.GetStoredField(field.getName()) == null) row.PutInternal(field.getName(), false);
            }
        }
    }
}

namespace Apex.System
{
    public static partial class SecurityRuntime
    {
        private static string ProfileUserType(string name)
        {
            bool Has(string s) => name.Contains(s, global::System.StringComparison.OrdinalIgnoreCase);
            return Has("Guest") ? "Guest" : Has("Partner") ? "PowerPartner" : Has("Customer Community") ? "CspLitePortal" : "Standard";
        }
    }
}

namespace Apex.System
{
    public static partial class SecurityRuntime
    {
        private static readonly global::System.Text.RegularExpressions.Regex OrgGroupQuery = new(
            @"\bfrom\s+Group\s+where\b.*(?:\bType\s*=\s*'Organization'|'AllInternalUsers')",
            global::System.Text.RegularExpressions.RegexOptions.IgnoreCase | global::System.Text.RegularExpressions.RegexOptions.Singleline);

        // Every org has the built-in group of all internal users.
        private static void PrepareOrgGroup(string query)
        {
            if (query == null || LocalDatabase.StoreHandler == null || query.IndexOf("Group", global::System.StringComparison.OrdinalIgnoreCase) < 0 || !OrgGroupQuery.IsMatch(query)) return;
            var id = ID.valueOf("00GORG000000001");
            if (Stored(id) != null) return;
            var group = SchemaCatalog.NewSObject("Group");
            group.Id = id;
            group.put("DeveloperName", "AllInternalUsers");
            group.put("Type", "Organization");
            LocalDatabase.StoreHandler(group);
        }
    }
}

namespace Apex.System
{
    using global::System;
    using global::System.Linq;
    using static Apex.System.FlowValues;

    internal sealed partial class FlowExecution
    {
        private void EmailSimple(global::System.Xml.Linq.XElement node)
        {
            var to = new List<string>();
            string subject = null, body = null;
            var rich = false;
            void Add(object v)
            {
                if (v is global::System.Collections.IEnumerable many && v is not string) { foreach (var x in many) Add(x); return; }
                foreach (var a in (Text(v) ?? "").Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)) to.add(a);
            }
            foreach (var input in node.All("inputParameters"))
            {
                var v = Value(input.Child("value"));
                switch (input.Str("name"))
                {
                    case "emailAddresses" or "emailAddressesArray" or "recipientAddresses": Add(v); break;
                    case "emailSubject": subject = Text(v); break;
                    case "emailBody": body = Text(v); break;
                    case "sendRichBody": rich = Bool(v); break;
                }
            }
            if (to.Count == 0) return;
            var mail = new Messaging.SingleEmailMessage();
            mail.setToAddresses(to);
            mail.setSubject(subject);
            if (rich) mail.setHtmlBody(body); else mail.setPlainTextBody(body ?? "");
            Messaging.sendEmail(new[] { mail });
        }
    }
}


namespace Apex.System
{
    using global::System;
    using global::System.Collections.Generic;
    using global::System.Linq;
    using global::System.Xml.Linq;

    public static partial class RecipesCompat
    {
        private static readonly Dictionary<string, (string Label, string Email, bool Send, string[] Objects)> Queues = new(StringComparer.OrdinalIgnoreCase);

        public static void RegisterQueue(string name, string xml)
        {
            var root = XDocument.Parse(xml).Root;
            Queues[name] = (Text(root, "name") ?? name, Text(root, "email"), Text(root, "doesSendEmailToMembers") == "true",
                root.Elements().Where(e => e.Name.LocalName == "queueSobject").Select(e => Text(e, "sobjectType")).Where(t => t != null).ToArray());
        }

        // Queues declared in metadata exist before any test runs.
        private static void SeedQueues(string soql)
        {
            if (Queues.Count == 0 || (soql.IndexOf("Group", StringComparison.OrdinalIgnoreCase) < 0 && soql.IndexOf("QueueSobject", StringComparison.OrdinalIgnoreCase) < 0)) return;
            if (CorpusApiRuntime.Stored(ID.valueOf("00GRCP000000001")) != null) return;
            var n = 0;
            var c = 0;
            foreach (var (name, q) in Queues.OrderBy(p => p.Key, StringComparer.OrdinalIgnoreCase))
            {
                var group = Put("Group", "00G", ++n, ("DeveloperName", name), ("Name", q.Label), ("Type", "Queue"), ("Email", q.Email), ("DoesSendEmailToMembers", q.Send));
                foreach (var o in q.Objects) Put("QueueSobject", "03g", ++c, ("QueueId", group.Id), ("SobjectType", o));
            }
        }
    }
}
