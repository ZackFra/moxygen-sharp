using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Apex.System
{
    public static class Wide6ECompat
    {
        // Java's lastIndexOf(str, from) finds the last match that starts at or before `from`.
        internal static int LastIndexOf(string value, string other, int start, StringComparison how)
        {
            if (start < 0) return -1;
            var from = global::System.Math.Min(start, value.Length - other.Length);
            if (from < 0) return -1;
            if (other.Length == 0) return from;
            return value.AsSpan(0, from + other.Length).LastIndexOf(other.AsSpan(), how);
        }

        // Replacing the empty string inserts the replacement around every character.
        internal static string ReplaceEmpty(string value, string with)
        {
            var sb = new StringBuilder(with);
            foreach (var c in value) sb.Append(c).Append(with);
            return sb.ToString();
        }

        public static string Bounded(string value) =>
            value != null && value.Length > 10_000_000 ? throw new StringException("String length exceeds maximum: 10000000") : value;

        internal static bool Same(object left, object right)
        {
            // List search compares an Id with a string as text.
            if (left is ID id && right is string text) return id.ToString() == text;
            return Wide22CCompat.Same(left, right);
        }

        internal const int JsonDepth = 1000;
        internal static readonly JsonDocumentOptions JsonOptions = new() { MaxDepth = JsonDepth };

        internal static string JsonText(JsonElement e)
        {
            try { return e.GetString(); }
            catch (InvalidOperationException) { var raw = e.GetRawText(); return Unescape(raw.Substring(1, raw.Length - 2)); }
        }

        internal static string JsonText(ref Utf8JsonReader r)
        {
            try { return r.GetString(); }
            catch (InvalidOperationException) { return Unescape(Encoding.UTF8.GetString(r.ValueSpan)); }
        }

        // Apex keeps unpaired surrogate escapes that System.Text.Json refuses.
        private static string Unescape(string s)
        {
            var sb = new StringBuilder(s.Length);
            for (var i = 0; i < s.Length; i++)
            {
                if (s[i] != '\\' || i + 1 >= s.Length) { sb.Append(s[i]); continue; }
                var c = s[++i];
                switch (c)
                {
                    case 'u': sb.Append((char)int.Parse(s.AsSpan(i + 1, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture)); i += 4; break;
                    case 'n': sb.Append('\n'); break;
                    case 't': sb.Append('\t'); break;
                    case 'r': sb.Append('\r'); break;
                    case 'b': sb.Append('\b'); break;
                    case 'f': sb.Append('\f'); break;
                    default: sb.Append(c); break;
                }
            }
            return sb.ToString();
        }

        // Unicode case folding in Java also pairs s with the long s.
        internal static string FoldLongS(string pattern)
        {
            if (pattern == null || !Regex.IsMatch(pattern, @"\(\?[a-z]*(?:i[a-z]*u|u[a-z]*i)[a-z]*[):]")) return pattern;
            var sb = new StringBuilder(pattern.Length + 16);
            var depth = 0;
            for (var i = 0; i < pattern.Length; i++)
            {
                var c = pattern[i];
                if (c == '\\' && i + 1 < pattern.Length)
                {
                    sb.Append(c).Append(pattern[++i]);
                    if (pattern[i] is 'p' or 'P' or 'x' or 'k' && i + 1 < pattern.Length && pattern[i + 1] is '{' or '<')
                    {
                        var end = pattern.IndexOf(pattern[i + 1] == '{' ? '}' : '>', i);
                        if (end > 0) { sb.Append(pattern, i + 1, end - i); i = end; }
                    }
                    continue;
                }
                if (c == '[') depth++;
                else if (c == ']' && depth > 0) depth--;
                else if (depth > 0 && i + 2 < pattern.Length && pattern[i + 1] == '-' && pattern[i + 2] is not (']' or '\\'))
                {
                    var hi = pattern[i + 2];
                    sb.Append(c).Append('-').Append(hi);
                    if (c <= 's' && 's' <= hi || c <= 'S' && 'S' <= hi) sb.Append('\u017F');
                    i += 2;
                    continue;
                }
                else if (c is 's' or 'S')
                {
                    sb.Append(depth > 0 ? c + "\u017F" : "[" + c + "\u017F]");
                    continue;
                }
                else if (c == '(' && i + 2 < pattern.Length && pattern[i + 1] == '?' && pattern[i + 2] == '<' && i + 3 < pattern.Length && pattern[i + 3] is not ('=' or '!'))
                {
                    var end = pattern.IndexOf('>', i);
                    if (end > 0) { sb.Append(pattern, i, end - i + 1); i = end; continue; }
                }
                sb.Append(c);
            }
            return sb.ToString();
        }

        internal static List<Database.MergeResult> OneMerge(List<Database.MergeResult> results)
        {
            if (results.Count < 2 || results.Any(r => !r.success)) return results;
            var all = results[0];
            foreach (var r in results.Skip(1))
            {
                all.mergedRecordIds.AddRange(r.mergedRecordIds);
                all.updatedRelatedIds.AddRange(r.updatedRelatedIds);
            }
            return new List<Database.MergeResult> { all };
        }

        internal static bool Allows(string o, OrgACompat.O flag)
        {
            if (OrgACompat.Object(o) is { } known) return known.Has(flag);
            if (Wide8CCompat.ReadOnlyObject(o, flag) || Wide16CDescribe.IsMetadata(o) && !SecurityRuntime.InEngine) return false;
            return !(flag is OrgACompat.O.Createable or OrgACompat.O.Updateable or OrgACompat.O.Deletable && o != null && !o.Contains("__") && o.EndsWith("History", StringComparison.Ordinal));
        }

        internal static void AfterInsert(SObject stored)
        {
            Wide16CSettings.AfterInsert(stored);
            switch (stored.ApiName)
            {
                case "ContentWorkspace": RecipesCompat.OpenLibrary(stored); break;
                case "ContentDocumentLink": RecipesCompat.FileInLibrary(stored); break;
                case "TimeSlot":
                    if (stored.GetStoredField("Type") == null) stored.put("Type", "Normal");
                    break;
                case "Attachment":
                    if (DataCompatRuntime.AsId(stored.GetStoredField("ParentId")) is { } parent && parent.to15().StartsWith("02s"))
                        CorpusApiRuntime.Stored(parent)?.put("HasAttachment", true);
                    break;
            }
        }
    }

    public partial class SObject
    {
        private static readonly Regex SubQuery = new(@"\bfrom\s+([A-Za-z_]\w*)", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static void NoteChildren(HashSet<string> names, string sub)
        {
            if (SubQuery.Match(sub) is { Success: true } m) names.Add("(" + m.Groups[1].Value);
        }

        private void CheckChildSelected(string name)
        {
            if (selected == null || name == null || SecurityRuntime.InEngine || children.ContainsKey(name) || selected.Contains("(" + name)) return;
            RequireKnownChild(name);
            throw new SObjectException($"SObject row was retrieved via SOQL without querying the requested field: {ApiName}.{name}");
        }
    }
}

namespace Apex.System
{
    public static partial class RecipesCompat
    {
        private static readonly string[] LibraryRights = "AddComment AddContent AddContentOBO ArchiveContent ChatterSharing DeleteContent DeliverContent FeatureContent ManageWorkspace ModifyComments OrganizeFileAndFolder TagContent".Split(' ');

        // Every org ships three library permissions.
        internal static void SeedLibraryRights(string soql)
        {
            if (soql.IndexOf("ContentWorkspace", StringComparison.OrdinalIgnoreCase) < 0 || CorpusApiRuntime.Stored(ID.valueOf("05PRCP000000001")) != null) return;
            var n = 0;
            foreach (var (name, type, rights) in new[] { ("Library Administrator", "Admin", "ManageWorkspace"), ("Author", "Author", "AddComment AddContent AddContentOBO ArchiveContent ChatterSharing DeliverContent TagContent"), ("Viewer", "Viewer", "AddComment ChatterSharing DeliverContent") })
            {
                var row = Put("ContentWorkspacePermission", "05P", ++n, ("Name", name), ("Type", type));
                var on = rights.Split(' ');
                foreach (var r in LibraryRights) row.put("Permissions" + r, on.Contains(r));
            }
        }

        private static ID LibraryRow(string type, string prefix, ID owner, params (string, object)[] values)
        {
            var row = SchemaCatalog.NewSObject(type);
            row.Id = ID.valueOf(prefix + owner.to15()[3..]);
            foreach (var (f, v) in values) row.put(f, v);
            LocalDatabase.StoreHandler(row);
            return row.Id;
        }

        // A new library gets a root folder and its creator as administrator.
        internal static void OpenLibrary(SObject w)
        {
            if (w.Id == null || LocalDatabase.StoreHandler == null) return;
            SeedLibraryRights("ContentWorkspace");
            var root = LibraryRow("ContentFolder", "07H", w.Id, ("Name", w.Id.ToString()));
            w.put("RootContentFolderId", root);
            w.put("WorkspaceType", "R");
            w.put("TagModel", "U");
            w.put("ShouldAddCreatorMembership", false);
            LibraryRow("ContentFolderLink", "07v", w.Id, ("ContentFolderId", root), ("ParentEntityId", w.Id), ("EnableFolderStatus", "C"));
            LibraryRow("ContentWorkspaceMember", "05A", w.Id, ("ContentWorkspaceId", w.Id), ("MemberId", UserInfo.getUserId()), ("MemberType", "U"), ("ContentWorkspacePermissionId", ID.valueOf("05PRCP000000001")));
        }

        internal static bool FileInLibrary(SObject link)
        {
            var target = DataCompatRuntime.AsId(link.GetStoredField("LinkedEntityId"));
            var doc = DataCompatRuntime.AsId(link.GetStoredField("ContentDocumentId"));
            if (target == null || doc == null || !target.to15().StartsWith("058") || LocalDatabase.StoreHandler == null) return false;
            if (DataCompatRuntime.AsId(CorpusApiRuntime.Stored(target)?.GetStoredField("RootContentFolderId")) is not { } root) return false;
            link.put("ShareType", "I");
            CorpusApiRuntime.Stored(doc)?.put("ParentId", target);
            LibraryRow("ContentFolderMember", "07I", link.Id ?? doc, ("ChildRecordId", doc), ("ParentContentFolderId", root));
            return true;
        }
    }

    internal static partial class StandardRecordDefaults
    {
        internal static Database.Error CheckAssignment(SObject r, bool inserting) =>
            inserting && r.ApiName == "PermissionSetAssignment" && DataCompatRuntime.AsId(r.GetStoredField("PermissionSetId")) is { } set && CorpusApiRuntime.IsDeleted(set)
                ? Err(StatusCode.FIELD_INTEGRITY_EXCEPTION, "Permission set doesn't exist") : CheckPermissionRow(r, inserting);
    }

    internal static class Wide6EZones
    {
        internal static readonly string[] All = "Pacific/Kiritimati|Pacific/Chatham|Antarctica/McMurdo|Pacific/Apia|Pacific/Auckland|Pacific/Fakaofo|Pacific/Kanton|Pacific/Tongatapu|Asia/Anadyr|Asia/Kamchatka|Pacific/Fiji|Pacific/Funafuti|Pacific/Kwajalein|Pacific/Majuro|Pacific/Nauru|Pacific/Norfolk|Pacific/Tarawa|Pacific/Wake|Pacific/Wallis|Antarctica/Macquarie|Asia/Magadan|Asia/Sakhalin|Asia/Srednekolymsk|Australia/Currie|Australia/Hobart|Australia/Lord_Howe|Australia/Melbourne|Australia/Sydney|Pacific/Bougainville|Pacific/Efate|Pacific/Guadalcanal|Pacific/Kosrae|Pacific/Noumea|Pacific/Pohnpei|Australia/Adelaide|Australia/Broken_Hill|Antarctica/DumontDUrville|Asia/Ust-Nera|Asia/Vladivostok|Australia/Brisbane|Australia/Lindeman|Pacific/Guam|Pacific/Port_Moresby|Pacific/Saipan|Pacific/Truk|Australia/Darwin|Asia/Chita|Asia/Dili|Asia/Jayapura|Asia/Khandyga|Asia/Seoul|Asia/Tokyo|Asia/Yakutsk|Pacific/Palau|Australia/Eucla|Antarctica/Casey|Asia/Brunei|Asia/Choibalsan|Asia/Hong_Kong|Asia/Irkutsk|Asia/Kuala_Lumpur|Asia/Kuching|Asia/Macau|Asia/Makassar|Asia/Manila|Asia/Shanghai|Asia/Singapore|Asia/Taipei|Asia/Ulaanbaatar|Australia/Perth|Antarctica/Davis|Asia/Bangkok|Asia/Barnaul|Asia/Ho_Chi_Minh|Asia/Hovd|Asia/Jakarta|Asia/Krasnoyarsk|Asia/Novokuznetsk|Asia/Novosibirsk|Asia/Phnom_Penh|Asia/Pontianak|Asia/Tomsk|Asia/Vientiane|Indian/Christmas|Asia/Yangon|Indian/Cocos|Asia/Bishkek|Asia/Dhaka|Asia/Omsk|Asia/Thimphu|Asia/Urumqi|Indian/Chagos|Asia/Kathmandu|Asia/Colombo|Asia/Kolkata|Antarctica/Mawson|Antarctica/Vostok|Asia/Almaty|Asia/Aqtau|Asia/Aqtobe|Asia/Ashgabat|Asia/Atyrau|Asia/Dushanbe|Asia/Karachi|Asia/Oral|Asia/Qostanay|Asia/Qyzylorda|Asia/Samarkand|Asia/Tashkent|Asia/Yekaterinburg|Indian/Kerguelen|Indian/Maldives|Asia/Kabul|Asia/Baku|Asia/Dubai|Asia/Muscat|Asia/Tbilisi|Asia/Yerevan|Europe/Astrakhan|Europe/Samara|Europe/Saratov|Europe/Ulyanovsk|Indian/Mahe|Indian/Mauritius|Indian/Reunion|Africa/Addis_Ababa|Africa/Asmera|Africa/Dar_es_Salaam|Africa/Djibouti|Africa/Kampala|Africa/Mogadishu|Africa/Nairobi|Antarctica/Syowa|Asia/Aden|Asia/Amman|Asia/Baghdad|Asia/Bahrain|Asia/Kuwait|Asia/Qatar|Asia/Riyadh|Europe/Istanbul|Europe/Kirov|Europe/Minsk|Europe/Moscow|Europe/Volgograd|Indian/Antananarivo|Indian/Comoro|Indian/Mayotte|Africa/Blantyre|Africa/Bujumbura|Africa/Cairo|Africa/Gaborone|Africa/Harare|Africa/Johannesburg|Africa/Juba|Africa/Khartoum|Africa/Kigali|Africa/Lubumbashi|Africa/Lusaka|Africa/Maputo|Africa/Maseru|Africa/Mbabane|Africa/Tripoli|Africa/Windhoek|Asia/Beirut|Asia/Famagusta|Asia/Gaza|Asia/Hebron|Asia/Jerusalem|Asia/Nicosia|Europe/Athens|Europe/Bucharest|Europe/Chisinau|Europe/Helsinki|Europe/Kaliningrad|Europe/Kyiv|Europe/Mariehamn|Europe/Riga|Europe/Sofia|Europe/Tallinn|Europe/Uzhgorod|Europe/Vilnius|Europe/Zaporozhye|Africa/Algiers|Africa/Bangui|Africa/Brazzaville|Africa/Ceuta|Africa/Douala|Africa/Kinshasa|Africa/Lagos|Africa/Libreville|Africa/Luanda|Africa/Malabo|Africa/Ndjamena|Africa/Niamey|Africa/Porto-Novo|Africa/Tunis|Arctic/Longyearbyen|Europe/Amsterdam|Europe/Andorra|Europe/Belgrade|Europe/Berlin|Europe/Bratislava|Europe/Brussels|Europe/Budapest|Europe/Busingen|Europe/Copenhagen|Europe/Gibraltar|Europe/Ljubljana|Europe/Luxembourg|Europe/Madrid|Europe/Malta|Europe/Monaco|Europe/Oslo|Europe/Paris|Europe/Podgorica|Europe/Prague|Europe/Rome|Europe/San_Marino|Europe/Sarajevo|Europe/Skopje|Europe/Stockholm|Europe/Tirane|Europe/Vaduz|Europe/Vatican|Europe/Vienna|Europe/Warsaw|Europe/Zagreb|Europe/Zurich|Africa/Abidjan|Africa/Accra|Africa/Bamako|Africa/Banjul|Africa/Bissau|Africa/Casablanca|Africa/Conakry|Africa/Dakar|Africa/El_Aaiun|Africa/Freetown|Africa/Lome|Africa/Monrovia|Africa/Nouakchott|Africa/Ouagadougou|Africa/Sao_Tome|America/Danmarkshavn|Antarctica/Troll|Atlantic/Canary|Atlantic/Faroe|Atlantic/Madeira|Atlantic/Reykjavik|Atlantic/St_Helena|Europe/Dublin|Europe/Guernsey|Europe/Isle_of_Man|Europe/Jersey|Europe/Lisbon|Europe/London|GMT|Atlantic/Azores|Atlantic/Cape_Verde|America/Noronha|America/Nuuk|America/Scoresbysund|Atlantic/South_Georgia|America/Araguaina|America/Argentina/Buenos_Aires|America/Argentina/Catamarca|America/Argentina/Cordoba|America/Argentina/Jujuy|America/Argentina/La_Rioja|America/Argentina/Mendoza|America/Argentina/Rio_Gallegos|America/Argentina/Salta|America/Argentina/San_Juan|America/Argentina/San_Luis|America/Argentina/Tucuman|America/Argentina/Ushuaia|America/Asuncion|America/Bahia|America/Belem|America/Cayenne|America/Fortaleza|America/Maceio|America/Miquelon|America/Montevideo|America/Paramaribo|America/Punta_Arenas|America/Recife|America/Santarem|America/Santiago|America/Sao_Paulo|Antarctica/Palmer|Antarctica/Rothera|Atlantic/Stanley|America/St_Johns|America/Anguilla|America/Antigua|America/Aruba|America/Barbados|America/Blanc-Sablon|America/Boa_Vista|America/Campo_Grande|America/Caracas|America/Cuiaba|America/Curacao|America/Dominica|America/Glace_Bay|America/Goose_Bay|America/Grenada|America/Guadeloupe|America/Guyana|America/Halifax|America/Kralendijk|America/La_Paz|America/Lower_Princes|America/Manaus|America/Marigot|America/Martinique|America/Moncton|America/Montserrat|America/Port_of_Spain|America/Porto_Velho|America/Puerto_Rico|America/Santo_Domingo|America/St_Barthelemy|America/St_Kitts|America/St_Lucia|America/St_Thomas|America/St_Vincent|America/Thule|America/Tortola|Atlantic/Bermuda|America/Bogota|America/Cancun|America/Cayman|America/Coral_Harbour|America/Detroit|America/Eirunepe|America/Grand_Turk|America/Guayaquil|America/Indiana/Indianapolis|America/Indiana/Marengo|America/Indiana/Petersburg|America/Indiana/Vevay|America/Indiana/Vincennes|America/Indiana/Winamac|America/Iqaluit|America/Jamaica|America/Kentucky/Louisville|America/Kentucky/Monticello|America/Lima|America/Montreal|America/Nassau|America/New_York|America/Nipigon|America/Panama|America/Pangnirtung|America/Port-au-Prince|America/Rainy_River|America/Rio_Branco|America/Thunder_Bay|America/Toronto|America/Winnipeg|Pacific/Easter|America/Bahia_Banderas|America/Belize|America/Chicago|America/Chihuahua|America/Costa_Rica|America/Edmonton|America/El_Salvador|America/Guatemala|America/Indiana/Knox|America/Indiana/Tell_City|America/Inuvik|America/Managua|America/Matamoros|America/Menominee|America/Merida|America/Mexico_City|America/Monterrey|America/North_Dakota/Beulah|America/North_Dakota/Center|America/North_Dakota/New_Salem|America/Ojinaga|America/Rankin_Inlet|America/Regina|America/Resolute|America/Swift_Current|America/Tegucigalpa|America/Yellowknife|Pacific/Galapagos|America/Boise|America/Cambridge_Bay|America/Creston|America/Dawson|America/Dawson_Creek|America/Denver|America/Fort_Nelson|America/Hermosillo|America/Mazatlan|America/Phoenix|America/Vancouver|America/Whitehorse|America/Los_Angeles|America/Santa_Isabel|America/Tijuana|Pacific/Pitcairn|America/Anchorage|America/Juneau|America/Metlakatla|America/Nome|America/Sitka|America/Yakutat|Pacific/Gambier|Pacific/Marquesas|America/Adak|Pacific/Honolulu|Pacific/Johnston|Pacific/Rarotonga|Pacific/Tahiti|Pacific/Midway|Pacific/Niue|Pacific/Pago_Pago".Split('|');
    }
}

namespace Apex.System
{
    // Passwordless registration needs an Experience Cloud site, which local runs do not have.
    public static partial class UserManagement
    {
        public static string initSelfRegistration(Auth.VerificationMethod method, SObject user) => throw new NoAccessException("Failed to get network info.");
        public static Auth.VerificationResult verifySelfRegistration(Auth.VerificationMethod method, string identifier, string code, string startUrl) => new(null, false, "Failed to get network info.");
        public static bool sendAsyncEmailConfirmation(string userId, string emailTemplateId, string networkId, string landingPageUrl) => true;
    }
}

namespace ConnectApi
{
    public enum PublishStatus { Draft, Live }
    public enum NavigationMenuItemType { DataSourceDriven, Event, ExternalLink, GlobalAction, InternalLink, MenuLabel, Modal, NavigationalTopic, SalesforceObject, SystemLink }

    public class NavigationMenuItem
    {
        public string actionType { get; set; }
        public string actionValue { get; set; }
        public string imageUrl { get; set; }
        public string label { get; set; }
        public string Label { get => label; set => label = value; }
        public string pageReference { get; set; }
        public Apex.System.List<NavigationMenuItem> subMenu { get; set; } = new();
        public string target { get; set; }
    }

    public class NavigationMenuItemCollection
    {
        public Apex.System.List<NavigationMenuItem> menuItems { get; set; } = new();
    }

    public static class NavigationMenu
    {
        public static NavigationMenuItemCollection getCommunityNavigationMenu(string communityId, string navigationLinkSetId, string navigationLinkSetDeveloperName, PublishStatus? publishStatus, bool? includeImageUrl, bool? addHomeMenuItem, Apex.System.List<NavigationMenuItemType> menuItemTypesToSkip)
        {
            if (Apex.System.Test.Running) throw new Apex.System.UnsupportedOperationException("ConnectApi methods are not supported in data siloed tests. Please use @IsTest(SeeAllData=true).");
            return new NavigationMenuItemCollection();
        }
    }
}
