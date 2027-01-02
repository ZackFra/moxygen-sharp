using System.Globalization;
using Clr = global::System;

namespace Apex.System;

// ---------- relational comparison of IDs ----------

public static class ApexIdOrder
{
    public static bool Lt(object left, object right) => Compare(left, right) < 0;
    public static bool Le(object left, object right) => Compare(left, right) <= 0;
    public static bool Gt(object left, object right) => Compare(left, right) > 0;
    public static bool Ge(object left, object right) => Compare(left, right) >= 0;

    private static int Compare(object left, object right)
    {
        if (left == null || right == null) return left == null ? (right == null ? 0 : -1) : 1;
        var a = ID.valueOf(left).to15();
        var b = ID.valueOf(right).to15();
        if (a.Length >= 3 && b.Length >= 3 && string.CompareOrdinal(a, 0, b, 0, 3) != 0)
            throw new StringException("Cannot compare IDs of different types: " + a + " and " + b);
        return string.CompareOrdinal(a, b);
    }
}

// ---------- small API additions ----------

public static partial class Network
{
    private const string Base = "https://moxygen-sharp.local";
    public static string getLoginUrl(string networkId) => networkId == null ? null : Base + "/" + networkId + "/login";
    public static string getLogoutUrl(string networkId) => networkId == null ? null : Base + "/" + networkId + "/secur/logout.jsp";
    public static string getSelfRegUrl(string networkId) => networkId == null ? null : Base + "/" + networkId + "/CommunitiesSelfReg";
}

// ---------- AppLauncher ----------

public static class AppLauncher
{
    public static class AppMenu
    {
        internal static readonly global::System.Collections.Generic.List<ID> OrgOrder = new();
        internal static readonly global::System.Collections.Generic.List<ID> UserOrder = new();
        internal static readonly Dictionary<string, bool> Visibility = new();

        public static void setOrgSortOrder(IEnumerable<ID> appIds) => Apply(OrgOrder, appIds);
        public static void setUserSortOrder(IEnumerable<ID> appIds) => Apply(UserOrder, appIds);

        public static void setAppVisibility(ID appId, bool isVisible)
        {
            if (appId == null) throw new NullPointerException("Argument cannot be null.");
            Visibility[appId.ToString()] = isVisible;
            foreach (var item in Items())
                if (Matches(item, appId)) item.put("IsVisible", isVisible);
        }

        internal static void Reset()
        {
            OrgOrder.Clear();
            UserOrder.Clear();
            Visibility.Clear();
        }

        private static IEnumerable<SObject> Items() => CorpusApiRuntime.All("AppMenuItem");

        private static bool Matches(SObject item, ID id) =>
            item.Id == id || (item.get("ApplicationId") is { } app && ID.valueOf(app) == id);

        private static void Apply(global::System.Collections.Generic.List<ID> order, IEnumerable<ID> appIds)
        {
            if (appIds == null) throw new NullPointerException("Argument cannot be null.");
            order.Clear();
            order.AddRange(appIds);
            var items = Items().ToArray();
            for (var i = 0; i < order.Count; i++)
                foreach (var item in items)
                    if (Matches(item, order[i])) item.put(ReferenceEquals(order, UserOrder) ? "UserSortOrder" : "SortOrder", i);
        }
    }
}

// ---------- custom sharing objects ----------

public static partial class CustomShareRuntime
{
    public static void Register(string shareName, string parentName)
    {
        if (!SchemaCatalog.Contains(parentName)) return;
        SchemaCatalog.GetType(parentName).getDescribe().AddChildRelationship(new ChildRelationshipDef("Shares", shareName, "ParentId"));
    }

    public static List<T> Children<T>(SObject parent) where T : SObject
    {
        var rows = parent.getSObjects("Shares");
        return rows == null ? new List<T>() : new List<T>(rows.OfType<T>());
    }
}

internal static class PlatformApi2Runtime
{
    internal static void Reset()
    {
        AppLauncher.AppMenu.Reset();
        global::ConnectApi.NamedCredentials.Reset();
    }
}
