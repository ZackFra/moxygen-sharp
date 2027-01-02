using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Apex.System;

public static partial class Wide6BCompat
{
    // Any batch converts to Database.Batchable<Object>.
    public static object asBatch(object job)
    {
        if (job == null || job is Database.Batchable<object>) return job;
        var contract = job.GetType().GetInterfaces().FirstOrDefault(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(Database.Batchable<>));
        return contract == null ? job : new BatchView(job);
    }

    internal static object Unwrap(object job) => job is BatchView v ? v.Inner : job;

    private sealed class BatchView : Database.Batchable<object>
    {
        public readonly object Inner;
        public BatchView(object inner) { Inner = inner; }
        public object start(Database.BatchableContext context) => AsyncCompat.BatchMethod(Inner, "start").Invoke(Inner, new object[] { context });
        public void execute(Database.BatchableContext context, List<object> scope) => AsyncCompat.RunChunks(Inner, context, AsyncCompat.BatchMethod(Inner, "execute"), scope.ToList(), int.MaxValue);
        public void finish(Database.BatchableContext context) => AsyncCompat.BatchMethod(Inner, "finish").Invoke(Inner, new object[] { context });
    }

    internal static string BatchPhase, BatchScope;

    internal static void TrackBatch(string phase, global::System.Collections.IEnumerable scope = null)
    {
        BatchPhase = phase;
        BatchScope = null;
        if (scope == null) return;
        var ids = scope.Cast<object>().OfType<SObject>().Where(r => r.Id != null).Select(r => r.Id.ToString()).ToArray();
        if (ids.Length > 0) BatchScope = string.Join(",", ids);
    }

    internal static void CheckConcrete(global::System.Type t)
    {
        if (t != null && (t.IsInterface || t.IsAbstract && t.Assembly != typeof(Wide6BCompat).Assembly))
            throw new TypeException("Cannot deserialize JSON as abstract type: " + (t.Assembly == typeof(Wide6BCompat).Assembly ? "System." : "") + t.FullName.Substring(t.Namespace == null ? 0 : t.Namespace.Length + 1).Replace('+', '.'));
    }

    public static IEnumerable<T> Rows<T>(object source)
    {
        if (source is IEnumerable<T> typed) return typed;
        if (source is Iterable<T> iterable) return Walk(iterable);
        return ApexCovariance.Cast<List<T>>(source);
    }

    private static IEnumerable<T> Walk<T>(Iterable<T> source)
    {
        var e = source.iterator();
        while (e.hasNext()) yield return e.next();
    }
}

public sealed partial class Datetime
{
    // Arithmetic on a Datetime counts days.
    public static Datetime operator +(Datetime left, int days) => left.addDays(days);
    public static Datetime operator -(Datetime left, int days) => left.addDays(-days);
    public static Datetime operator +(Datetime left, long days) => left.addDays((int)days);
    public static Datetime operator -(Datetime left, long days) => left.addDays((int)-days);
    public static Datetime operator +(Datetime left, decimal days) => left.Shift((long)(days * TimeSpan.TicksPerDay));
    public static Datetime operator -(Datetime left, decimal days) => left.Shift(-(long)(days * TimeSpan.TicksPerDay));
    public static Datetime operator +(Datetime left, double days) => left.Shift((long)(days * TimeSpan.TicksPerDay));
    public static Datetime operator -(Datetime left, double days) => left.Shift(-(long)(days * TimeSpan.TicksPerDay));
}

public partial class Messaging
{
    public abstract partial class Email
    {
        public string subject { get; set; }
        public string emailPriority { get; set; } = "Normal";
        public void setSubject(string value) => subject = value;
        public string getSubject() => subject;
        public void setEmailPriority(string value) => emailPriority = Choice(value, "emailPriority", "Highest", "High", "Normal", "Low", "Lowest");
        public string getEmailPriority() => emailPriority;
    }
}

public partial class DescribeSObjectResult
{
    public bool getHasSubtypes() => hasSubtypes();
}

public enum DomainType
{
    CONTENT_DOMAIN, EXPERIENCE_CLOUD_SITES_BUILDER_DOMAIN, EXPERIENCE_CLOUD_SITES_DOMAIN, EXPERIENCE_CLOUD_SITES_LIVE_PREVIEW_DOMAIN,
    EXPERIENCE_CLOUD_SITES_PREVIEW_DOMAIN, LIGHTNING_DOMAIN, LIGHTNING_CONTAINER_COMPONENT_DOMAIN, ORG_MY_DOMAIN,
    SALESFORCE_SITES_DOMAIN, SALESFORCE_SITES_SECURE_DOMAIN, SETUP_DOMAIN, VISUALFORCE_DOMAIN, CMS_DOMAIN, SCRT2_DOMAIN, CUSTOMER_360_DOMAIN, CUSTOMER_360_ADMIN_DOMAIN
}

public class MxDomain
{
    internal string MyDomain, Sandbox, Package, Sites;
    internal DomainType Kind;
    public string getMyDomainName() => MyDomain;
    public string getSandboxName() => Sandbox;
    public string getPackageName() => Package;
    public string getSitesSubdomainName() => Sites;
    public DomainType getDomainType() => Kind;
}


public static class DomainParser
{
    private static readonly (string Suffix, DomainType Kind)[] Suffixes =
    {
        (".my.salesforce-setup.com", DomainType.SETUP_DOMAIN), (".my.salesforce.com", DomainType.ORG_MY_DOMAIN),
        (".lightning.force.com", DomainType.LIGHTNING_DOMAIN), (".vf.force.com", DomainType.VISUALFORCE_DOMAIN),
        (".file.force.com", DomainType.CONTENT_DOMAIN), (".my.site.com", DomainType.EXPERIENCE_CLOUD_SITES_DOMAIN),
        (".my.salesforce-sites.com", DomainType.SALESFORCE_SITES_DOMAIN), (".my.salesforce-scrt.com", DomainType.SCRT2_DOMAIN),
    };

    public static MxDomain parse(Url url) => parse((url ?? throw new NullPointerException("Argument cannot be null.")).getHost());

    public static MxDomain parse(string hostname)
    {
        if (hostname == null) throw new NullPointerException("Argument cannot be null.");
        var host = hostname.ToLowerInvariant();
        if (host == Url.getOrgDomainUrl().getHost()) return new MxDomain { MyDomain = host.Split('.')[0], Kind = DomainType.ORG_MY_DOMAIN };
        foreach (var (suffix, kind) in Suffixes)
        {
            if (!host.EndsWith(suffix, StringComparison.Ordinal)) continue;
            var head = host[..^suffix.Length];
            var dot = head.IndexOf('.');
            if (dot >= 0) head = head[..dot];
            var parts = head.Split("--");
            var d = new MxDomain { MyDomain = parts[0], Kind = kind };
            if (parts.Length > 1)
            {
                if (kind == DomainType.VISUALFORCE_DOMAIN) { d.Package = parts[^1]; if (parts.Length > 2) d.Sandbox = parts[1]; }
                else d.Sandbox = parts[1];
            }
            return d;
        }
        throw new InvalidParameterValueException("Hostname must be a valid Salesforce hosted domain");
    }
}

public static partial class CorpusApiRuntime
{
    internal static bool InFinalizer;
}

public static partial class SecurityRuntime
{
    private static readonly string[] ExtraProfiles = { "Standard Platform User", "Solution Manager", "Contract Manager" };

    private static readonly Regex ProfileAssignment = new(@"\bPermissionSet\.(?:IsOwnedByProfile|Profile\.Name)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static Action<Definition, ID> emitProfile;

    // Less common standard profiles appear once a query names them.
    private static void SeedNamedProfiles(string query)
    {
        if (query == null || query.IndexOf("Profile", StringComparison.OrdinalIgnoreCase) < 0) return;
        for (var i = 0; i < ExtraProfiles.Length; i++)
        {
            var name = ExtraProfiles[i];
            if (emitProfile == null || query.IndexOf(name, StringComparison.OrdinalIgnoreCase) < 0 || Find("P:" + name) != null) continue;
            var id = ID.valueOf("00eXTR" + (i + 1).ToString("000000000"));
            if (Stored(id) != null) continue;
            var added = new Apex.SObjects.Profile { Id = id, Name = name, DeveloperName = name.Replace(' ', '_') };
            added.put("UserType", "Standard");
            LicenseNamedProfile(added);
            LocalDatabase.StoreHandler(added);
            emitProfile(StandardDefinition(name), id);
        }
    }

    private static readonly Dictionary<string, string[]> ClassAccess = new(StringComparer.OrdinalIgnoreCase);

    private static void ReadClassAccess(string name, bool profile, XElement root)
    {
        var granted = root.Elements().Where(e => e.Name.LocalName == "classAccesses" && Flag(e, "enabled"))
            .Select(e => Text(e, "apexClass")).Where(c => c != null).ToArray();
        if (granted.Length > 0) ClassAccess[(profile ? "P:" : "S:") + name] = granted;
    }

    // Access to an Apex class is a SetupEntityAccess row.
    public static void FillClassAccess(string query)
    {
        if (ClassAccess.Count == 0 || query == null || query.IndexOf("SetupEntityAccess", StringComparison.OrdinalIgnoreCase) < 0) return;
        if (Stored(ID.valueOf("0J0CLS000000001")) != null) return;
        LocalDatabase.QueryHandler?.Invoke("SELECT Id FROM ApexClass LIMIT 1", new Map<string, object>());
        var classes = new Dictionary<string, ID>(StringComparer.OrdinalIgnoreCase);
        foreach (var c in All("ApexClass")) classes[Convert.ToString(c.GetStoredField("Name")) ?? ""] = c.Id;
        var n = 0;
        foreach (var (id, d) in BySet)
        {
            if (!ClassAccess.TryGetValue((d.IsProfile ? "P:" : "S:") + d.Name, out var granted)) continue;
            foreach (var c in granted)
                if (classes.TryGetValue(c, out var target))
                    LocalDatabase.StoreHandler(new Apex.SObjects.SetupEntityAccess
                    {
                        Id = ID.valueOf("0J0CLS" + (++n).ToString("000000000")), ParentId = id, SetupEntityId = target, SetupEntityType = "ApexClass"
                    });
        }
    }
}

    public static partial class TriggerDispatcher
    {
        // Publishing a file version or linking a file also updates its document.
        private static List<Database.SaveResult> PublishDocuments(List<SObject> records, List<Database.SaveResult> results, bool allOrNone)
        {
            if (!HasTriggers || records == null || results == null) return results;
            List<SObject> docs = null;
            for (var i = 0; i < records.size() && i < results.size(); i++)
            {
                if (records[i]?.ApiName is not ("ContentVersion" or "ContentDocumentLink") || !results[i].isSuccess()) continue;
                var doc = DataCompatRuntime.AsId(CorpusApiRuntime.Stored(results[i].getId())?.GetStoredField("ContentDocumentId"));
                if (doc == null || docs != null && docs.Any(x => x.Id == doc)) continue;
                var d = SchemaCatalog.NewSObject("ContentDocument");
                d.Id = doc;
                (docs ??= new List<SObject>()).add(d);
            }
            if (docs != null && HasRelevant(docs, "update")) Database.UpdateWithoutLimits(docs, allOrNone);
            return results;
        }
    }

public static partial class SharingRuntime
{
    // Every role owns a group of type Role.
    public static void FillRoleGroups(string query)
    {
        FillSubordinateGroups(query);
        if (query == null || query.IndexOf("RelatedId", StringComparison.OrdinalIgnoreCase) < 0 || query.IndexOf("Group", StringComparison.OrdinalIgnoreCase) < 0) return;
        var roles = CorpusApiRuntime.All("UserRole").ToArray();
        if (roles.Length == 0) return;
        var have = CorpusApiRuntime.All("Group").Where(g => SecurityRuntime.Same(Str(g, "Type"), "Role")).Select(g => Id(g, "RelatedId")).ToHashSet();
        var n = 1;
        foreach (var role in roles)
        {
            if (have.Contains(role.Id)) continue;
            while (SecurityRuntime.Stored(ID.valueOf("00GSYS" + n.ToString("000000000"))) != null) n++;
            Seed("Group", "00GSYS" + n.ToString("000000000"), ("Type", "Role"), ("DeveloperName", Str(role, "DeveloperName")), ("RelatedId", role.Id), ("DoesIncludeBosses", true));
        }
    }
}

// The spelling a member had in Apex source.
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class MxJsonNameAttribute : Attribute
{
    public readonly string Name;
    public MxJsonNameAttribute(string name) { Name = name; }
}

public static partial class JSON
{
    private static JSONException Cycle() => new("Cycle detected. Multiple references to the same object");
}
