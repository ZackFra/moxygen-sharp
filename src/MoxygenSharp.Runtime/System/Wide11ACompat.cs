using System.Runtime.CompilerServices;
using Rx = global::System.Text.RegularExpressions.Regex;
using RxO = global::System.Text.RegularExpressions.RegexOptions;
using ClrType = global::System.Type;
using AccessLevel = Apex.System.System.AccessLevel;
using G = global::System.Collections.Generic;

namespace Apex.System;

public static class Wide11ACompat
{
    internal const string NotComparable = "One or more of the items in this list is not Comparable.";
    internal const string Concurrent = "Cannot modify a collection while it is being iterated.";

    // Markers that carry the source position of static initializer blocks to the transpiler.
    public static void InitBegin() { }
    public static void InitEnd(string fields) { }

    // ---------- instanceof ----------

    // Apex answers true when a list of records held as Object is tested against a record type.
    public static bool Is<T>(object value) where T : class => IterableOrigin.Is<T>(value) || IsRecordList(value, typeof(T));

    internal static bool IsRecordList(object value, ClrType target)
    {
        if (value is not IApexView view || value is not global::System.Collections.IList) return false;
        if (target != typeof(AggregateResult) && !typeof(SObject).IsAssignableFrom(target)) return false;
        var root = ApexCovariance.RootOf(view);
        var element = root.ElementType;
        if (element != typeof(AggregateResult) && !typeof(SObject).IsAssignableFrom(element)) return false;
        if (target == typeof(SObject)) return true;
        string known = null;
        if (element != typeof(SObject)) known = element.Name;
        else if (root is QueryRows rows) known = rows.Count > 0 ? rows[0]?.ApiName : rows.QueriedType;
        else if (root is List<SObject> { Converted: true } converted && converted.Count > 0) known = converted[0]?.ApiName;
        return known == null || string.Equals(known, target.Name, StringComparison.OrdinalIgnoreCase);
    }

    // ---------- text ----------

    private const string Seen = "SYSTEM_MODE=(already output), USER_MODE=(already output), currentAccessPermissions=";

    internal static string LevelText(AccessLevel level) => level == AccessLevel.USER_MODE
        ? $"AccessLevel:[SYSTEM_MODE=AccessLevel:[{Seen}SYSTEM_MODE, permSetId=null], USER_MODE=(already output), currentAccessPermissions=USER_MODE, permSetId=null]"
        : $"AccessLevel:[SYSTEM_MODE=(already output), USER_MODE=AccessLevel:[{Seen}USER_MODE, permSetId=null], currentAccessPermissions=SYSTEM_MODE, permSetId=null]";

    public static string toString(this AccessLevel level) => LevelText(level);
    public static string toString(this AccessLevel? level) => level is { } l ? LevelText(l) : null;

    internal static string Delegate(object owner, string type)
    {
        var name = type[(type.LastIndexOf('.') + 1)..];
        return $"{name}:[delegate={type}@{RuntimeHelpers.GetHashCode(owner):x}]";
    }

    // ---------- sorting ----------

    public static int Compared(ApexInteger result) => result is null ? throw new ListException(NotComparable) : result.v;
    public static int Ordered(ApexInteger result) => result is null ? throw new ListException("One or more of the items in this list cannot be compared.") : result.v;

    private static int Rank(object v) => v switch
    {
        ID => 0, Date => 1, Time => 2, SObjectType => 3, bool => 4,
        int or long or decimal or double or float or short or byte => 5,
        string => 6, Datetime => 7, _ => -1
    };

    private static int Kind(object v) => v switch { long => 2, int or short or byte => 1, decimal => 0, _ => -1 };

    // Handles the sorts that plain comparison gets wrong: enums and lists of mixed types.
    internal static bool Sort<T>(List<T> list)
    {
        if (list == null || list.Count < 2) return false;
        var type = Nullable.GetUnderlyingType(typeof(T)) ?? typeof(T);
        if (type.IsEnum)
        {
            if (list.Any(i => i != null)) throw new ListException(NotComparable);
            return false;
        }
        if (typeof(T) != typeof(object)) return false;
        var items = list.Where(i => i != null).Select(i => ApexBoxing.Unbox(i)).ToList();
        if (items.Any(i => i is Enum)) throw new ListException(NotComparable);
        if (items.Count < 2 || items.Any(i => i is Comparable)) return false;
        var kinds = items.Select(i => i.GetType()).Distinct().ToList();
        if (kinds.Count < 2) return false;
        if (items.All(i => i is SObject)) return false;
        if (items.Any(i => Rank(i) < 0) || items.Count(i => i is SObjectType) > 1) throw new ListException(NotComparable);
        list.StableSort((a, b) =>
        {
            if (a == null) return b == null ? 0 : -1;
            if (b == null) return 1;
            object x = ApexBoxing.Unbox(a), y = ApexBoxing.Unbox(b);
            int rx = Rank(x), ry = Rank(y);
            if (rx != ry) return rx.CompareTo(ry);
            if (rx == 5)
            {
                if (Kind(x) != Kind(y)) return Kind(x) != 0 && Kind(y) != 0 ? Kind(x).CompareTo(Kind(y)) : 0;
                return Convert.ToDecimal(x).CompareTo(Convert.ToDecimal(y));
            }
            return ApexValues.Compare(x, y);
        });
        return true;
    }

    // ---------- UserRecordAccess ----------

    private const string AccessFilterRule = "Can filter on only UserId = [single ID], either RecordId = [single ID] or RecordId IN [list of IDs], and Has*Access = true";
    private static readonly Rx AccessColumn = new(@"^Has(Read|Edit|Delete|Transfer|All)Access$", RxO.IgnoreCase);

    internal static void CheckAccessQuery(string soql, string where)
    {
        var masked = DataCompatRuntime.Mask(soql);
        var head = Rx.Match(masked, @"^\s*SELECT\s+(.*?)\s+FROM\b", RxO.IgnoreCase | RxO.Singleline);
        if (!head.Success) return;
        var columns = head.Groups[1].Value.Split(',').Select(c => c.Trim()).ToArray();
        if (!columns.Any(c => c.Equals("RecordId", StringComparison.OrdinalIgnoreCase))) throw new QueryException("RecordId field must be selected");
        if (columns.Any(c => !c.Equals("RecordId", StringComparison.OrdinalIgnoreCase) && !c.Equals("MaxAccessLevel", StringComparison.OrdinalIgnoreCase) && !AccessColumn.IsMatch(c)))
            throw new QueryException("Can select only RecordId, a Has*Access field, and MaxAccessLevel");
        var filter = Rx.Replace(DataCompatRuntime.Mask(where), @"\b(ORDER\s+BY|LIMIT|OFFSET)\b.*", "", RxO.IgnoreCase | RxO.Singleline);
        var used = 0;
        foreach (global::System.Text.RegularExpressions.Match m in Rx.Matches(filter, @"(?<![\w.:])(\w+)\s*(!=|<>|<=|>=|=|<|>|\bNOT\s+IN\b|\bIN\b|\bLIKE\b)\s*([^\s)]*)", RxO.IgnoreCase))
        {
            var field = m.Groups[1].Value;
            if (field.Equals("UserId", StringComparison.OrdinalIgnoreCase) || field.Equals("RecordId", StringComparison.OrdinalIgnoreCase)) continue;
            if (!AccessColumn.IsMatch(field) || m.Groups[2].Value != "=" || !m.Groups[3].Value.Equals("true", StringComparison.OrdinalIgnoreCase) || ++used > 1)
                throw new QueryException(AccessFilterRule);
        }
        if (used == 0 && columns.All(c => c.Equals("RecordId", StringComparison.OrdinalIgnoreCase)))
            throw new QueryException("Where clause must contain Has*Access = true when selecting only RecordId");
    }
}

// ---------- live key sets ----------

internal interface IKeyOwner<T>
{
    void DropKey(T key);
    void DropKeys();
}

public partial class Map<TKey, TValue> : IKeyOwner<TKey>
{
    private G.List<WeakReference<Set<TKey>>> keyViews;

    public Set<TKey> LiveKeys()
    {
        var view = new Set<TKey>(AllKeys) { Owner = this };
        keyViews ??= new();
        if (keyViews.Count >= 8 && (keyViews.Count & (keyViews.Count - 1)) == 0) keyViews.RemoveAll(w => !w.TryGetTarget(out _));
        keyViews.Add(new WeakReference<Set<TKey>>(view));
        return view;
    }

    private void EachView(Action<Set<TKey>> act)
    {
        for (var i = keyViews.Count - 1; i >= 0; i--)
        {
            if (keyViews[i].TryGetTarget(out var view)) act(view);
            else keyViews.RemoveAt(i);
        }
    }

    private void KeyAdded(TKey key) => EachView(v => v.Mirror(key, true));
    private void KeyDropped(TKey key) => EachView(v => v.Mirror(key, false));
    private void KeysDropped() => EachView(v => v.Reset(null));
    private void KeysReplaced() => EachView(v => v.Reset(AllKeys));

    void IKeyOwner<TKey>.DropKey(TKey key) => W24BDropKey(key);
    void IKeyOwner<TKey>.DropKeys() => W24BDropKeys();
}

public partial class Set<T>
{
    internal IKeyOwner<T> Owner;
    private int version;

    internal void Mirror(T key, bool present)
    {
        if (present) base.Add(key);
        else base.Remove(key);
    }

    internal void Reset(IEnumerable<T> keys)
    {
        base.Clear();
        if (keys != null) foreach (var k in keys) base.Add(k);
    }

    private bool AddItem(T item)
    {
        if (Owner != null) throw new FinalException("Collection is read-only");
        if (!Add(item)) return false;
        version++;
        return true;
    }

    private bool RemoveItem(T item)
    {
        if (!Remove(item)) return false;
        version++;
        if (Owner != null) Owner.DropKey(item);
        return true;
    }

    private void ClearItems()
    {
        if (Owner == null) { if (Count > 0) version++; Clear(); return; }
        if (Count == 0) return;
        version++;
        Owner.DropKeys();
        Clear();
    }

    // foreach over a set held by user code.
    public new SetWalk GetEnumerator() => new(this);

    private Iterator<T> KeyIterator()
    {
        var snapshot = this.ToArray();
        var seen = version;
        var at = 0;
        void Check() { if (seen != version) throw new FinalException(Wide11ACompat.Concurrent); }
        return new CustomIterator<T>(() => { Check(); return at < snapshot.Length; }, () =>
        {
            Check();
            return at < snapshot.Length ? snapshot[at++] : throw new NoSuchElementException("Iterator has no more elements");
        });
    }

    private IEnumerator<T> Walk()
    {
        var snapshot = this.ToArray();
        var seen = version;
        for (var i = 0; ; i++)
        {
            if (seen != version) throw new FinalException(Wide11ACompat.Concurrent);
            if (i == snapshot.Length) yield break;
            yield return snapshot[i];
        }
    }
}

// ---------- JSON ----------

public static partial class JSON
{
    private static JSONException ObjectUnsupported() => new("Apex Type unsupported in JSON: Object");

    private static bool TopLevel(object untyped, Type apexType, ClrType target)
    {
        if (!userRead || target == null) return false;
        if (target == typeof(List<object>) && untyped is global::System.Collections.IList { Count: > 0 }) throw ObjectUnsupported();
        if (target == typeof(Map<string, object>) && untyped is Map<string, object> { Count: > 0 }) throw ObjectUnsupported();
        if (target == typeof(object))
        {
            if (!string.Equals(apexType.getName(), "Object", StringComparison.OrdinalIgnoreCase)) return false;
            if (untyped != null) throw ObjectUnsupported();
            return true;
        }
        if (untyped != null && (Nullable.GetUnderlyingType(target) ?? target).IsEnum)
        {
            if (untyped is Map<string, object>) return true;
            throw new JSONException("Malformed JSON: Expected '{' at the beginning of object");
        }
        return false;
    }

    // Collections of Object match the untyped shape, so conversion would hand them back unchecked.
    private static void CheckObjectItems(object value, ClrType target)
    {
        if (!userRead || value == null) return;
        if (target == typeof(List<object>) && value is global::System.Collections.IList { Count: > 0 }) throw ObjectUnsupported();
        if (target == typeof(Map<string, object>) && value is Map<string, object> { Count: > 0 }) throw ObjectUnsupported();
    }

    private static object Element(object value, ClrType target, bool strict)
    {
        if (userRead && target == typeof(object)) throw ObjectUnsupported();
        CheckObjectItems(value, target);
        return ConvertValue(value, target, strict);
    }

    private static object KeyElement(string key, ClrType target, bool strict)
    {
        if (userRead && target == typeof(object)) throw new JSONException("No mapping for apex type: Object");
        return ConvertValue(key, target, strict);
    }

    private static object Member(object value, ClrType target, object owner, bool strict)
    {
        if (userRead && value != null && target == typeof(object) && owner.GetType().Assembly != typeof(JSON).Assembly) throw ObjectUnsupported();
        CheckObjectItems(value, target);
        return ConvertValue(value, target, strict);
    }
}

// ---------- text ----------

public static partial class ApexText
{
    private static string ErrorFields(Exception error, G.HashSet<object> path)
    {
        var shape = Shapes.GetValue(error.GetType(), Describe);
        if (shape.Fields.Length == 0) return ":[]: ";
        path ??= new G.HashSet<object>(ReferenceEqualityComparer.Instance);
        if (!path.Add(error)) return ":[(already output)]: ";
        try { return ":[" + string.Join(", ", shape.Fields.Select(f => f.Name + "=" + Format(f.Read(error), path))) + "]: "; }
        finally { path.Remove(error); }
    }
}

public static partial class ApexValues
{
    private static bool Hashed(object v) => v != null && v is not string && !v.GetType().IsValueType && v.GetType().Namespace != "Moxygen" && Custom(v.GetType()) is { Hash: not null };

    internal static int SystemHash(object v) => v.GetType().Namespace == "Moxygen" || v is SObject ? v.GetHashCode() : InstanceHash(v);
}

public partial class Type
{
    private string Unconstructable() => Wide16CUnconstructable() ?? (
        clrType != null && clrType.IsClass && !clrType.IsAbstract && clrType.Assembly != typeof(Type).Assembly && clrType.Namespace != "Moxygen"
            ? name + " does not have a no-arg constructor" : name + " cannot be constructed");
}

// ---------- security ----------

public static partial class SecurityRuntime
{
    internal sealed partial class Grant
    {
        public bool Minimum;
        public bool BuiltIn;
        public readonly G.HashSet<string> UserPermissions = new(StringComparer.OrdinalIgnoreCase);
        public bool Holds(string permission) => UserPermissions.Contains(permission);
    }

    private static readonly string[] GatingPermissions =
    {
        "ViewRoles", "RunReports", "EditTask", "EditEvent", "CreateTopics", "AssignTopics", "CreateCustomizeFilters",
        "ManageUsers", "ManageInternalUsers", "AssignPermissionSets", "ManageProfilesPermissionsets", "ManageRoles", "CustomizeApplication",
        "CreateCustomizeReports", "ManageCssUsers"
    };

    private static void AddWide11Access(Grant grant, SObject set, Definition d)
    {
        foreach (var p in GatingPermissions)
            if (set.GetStoredField("Permissions" + p) is true || d?.UserPermissions.Contains(p) == true) grant.UserPermissions.Add(p);
        if (d is not { IsProfile: true }) return;
        if (Same(d.Name, MinimumProfile)) grant.Minimum = grant.BuiltIn = true;
        else if (d.Standard && (Same(d.Name, StandardProfile) || Same(d.Name, MarketingProfile))) grant.BuiltIn = true;
    }

    private static G.HashSet<string> Names(string names) => new(names.Split(' '), StringComparer.OrdinalIgnoreCase);

    private static readonly G.HashSet<string> SetupRead = Names(
        "Profile PermissionSet PermissionSetAssignment PermissionSetGroup PermissionSetLicense PermissionSetLicenseAssign Organization " +
        "ApexClass ApexTrigger ApexPage ApexComponent AsyncApexJob CronTrigger CronJobDetail UserLicense ObjectPermissions FieldPermissions " +
        "SetupEntityAccess CustomPermission FlowDefinitionView OrgWideEmailAddress EmailServicesFunction");

    private static readonly G.HashSet<string> OpenRead = Names(
        "Folder EventBusSubscriber EntityDefinition EntityParticle FieldDefinition TabDefinition ProcessInstance ProcessInstanceStep " +
        "UserPreference UserRecordAccess FiscalYearSettings Period AppMenuItem QueueSobject");

    private static readonly G.HashSet<string> HiddenUserFields = Names(
        "AccountId ContactId IndividualId NumberOfFailedLogins ProfileId UserRoleId UserPreferencesApexPagesDeveloperMode " +
        "UserPreferencesNewLightningReportRunPageEnabled UserPreferencesPreviewLightning UserPreferencesReceiveNoNotificationsAsApprover " +
        "UserPreferencesReceiveNotificationsAsDelegatedApprover");

    private static bool Administers(Grant g) => g.Holds("ManageUsers") || g.Holds("ManageInternalUsers") || g.Holds("AssignPermissionSets") ||
        g.Holds("ManageProfilesPermissionsets") || g.Holds("CustomizeApplication") || g.AllMetadata;

    private static bool SeesSetup(Grant g) => g.ViewSetup || g.ViewAllData || Administers(g);

    // Access the built-in non-administrator profiles hold on objects outside ObjectPermissions.
    private static Crud? Wide11Access(Grant grant, string name)
    {
        if (!grant.BuiltIn || name.Contains("__")) return null;
        if (Administers(grant)) return null;
        if (SetupRead.Contains(name)) return SeesSetup(grant) ? Crud.Read : Crud.None;
        if (OpenRead.Contains(name)) return Crud.Read;
        switch (name.ToLowerInvariant())
        {
            case "user": return Rcu;
            case "group": case "authsession": return Crud.Read | Crud.Delete;
            case "groupmember": return Crud.Read | Crud.Create | Crud.Delete;
            case "processinstanceworkitem": return Crud.Read | Crud.Edit | Crud.Delete;
            case "logingeo": return grant.ViewAllData ? Crud.Read : Crud.None;
            case "userrole": return grant.Standard || SeesSetup(grant) || grant.Holds("ViewRoles") || grant.Holds("ManageRoles") ? Crud.Read : Crud.None;
            case "report": return grant.Standard || grant.ViewAllData || grant.Holds("RunReports") || grant.Holds("CreateCustomizeReports") ? Crud.Read : Crud.None;
            case "topic":
                if (grant.Standard) return Rcu;
                return grant.Holds("CreateTopics") ? Crud.Read | Crud.Create : Crud.Read;
            case "task" when grant.Minimum: return grant.Holds("EditTask") ? Crud.All : Crud.Read;
            case "event" when grant.Minimum: return grant.Holds("EditEvent") ? Crud.All : Crud.Read;
            case "collaborationgroup" when grant.Minimum: return Crud.Read | Crud.Edit | Crud.Delete;
        }
        return null;
    }

    internal static bool? UserFieldGrant(Grant grant, string target, DescribeFieldResult field, AccessOp op)
    {
        if (!grant.BuiltIn || !Same(target, "User") || Administers(grant)) return null;
        var name = field.getName();
        if (!HiddenUserFields.Contains(name)) return null;
        if (op != AccessOp.Read) return false;
        return SeesSetup(grant);
    }

    internal static bool HiddenRelation(Grant grant, string target, DescribeFieldResult field) => (Wide17DField(grant, target, field, AccessOp.Read) ?? UserFieldGrant(grant, target, field, AccessOp.Read)) == false;
}
