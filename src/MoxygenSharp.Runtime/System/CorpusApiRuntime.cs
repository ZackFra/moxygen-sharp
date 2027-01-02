using System.Reflection;
using System.Text.RegularExpressions;

namespace Apex.System;

public enum Quiddity
{
    SYNCHRONOUS, FUTURE, QUEUEABLE, BATCH_APEX, SCHEDULED, RUNTEST_SYNC, RUNTEST_ASYNC,
    ANONYMOUS, AURA, BATCH_ACS, BATCH_CHUNK_PARALLEL, BATCH_CHUNK_SERIAL, BULK_API, COMMERCE_INTEGRATION,
    DISCOVERABLE_LOGIN, EXTERNAL_SERVICE_CALLBACK, FUNCTION_CALLBACK, INBOUND_EMAIL_SERVICE, INVOCABLE_ACTION,
    IOT, POST_INSTALL_SCRIPT, QUICK_ACTION, REMOTE_ACTION, REST, RUNTEST_DEPLOY, SOAP, TRANSACTION_FINALIZER_QUEUEABLE,
    TRANSACTION_SECURITY_POLICY, UNDEFINED, VF
}

public class Request
{
    private static Request root = new(null);
    private static readonly Stack<Request> Scopes = new();
    private readonly string id = Guid.NewGuid().ToString("N").Substring(0, 22);
    private readonly Quiddity? quiddity;

    private Request(Quiddity? quiddity) { this.quiddity = quiddity; }

    public static Request getCurrent() => Scopes.Count > 0 ? Scopes.Peek() : root;
    public string getRequestId() => id;

    public Quiddity getQuiddity()
    {
        if (quiddity is { } fixedValue) return Wide12CCompat.Quiddity(fixedValue);
        if (Test.Running && (AsyncRuntime.IsQueueable || AsyncRuntime.IsBatch || AsyncRuntime.IsFuture || AsyncRuntime.IsScheduled)) return Quiddity.RUNTEST_ASYNC;
        if (AsyncRuntime.IsQueueable) return Quiddity.QUEUEABLE;
        if (AsyncRuntime.IsBatch) return Quiddity.BATCH_APEX;
        if (AsyncRuntime.IsFuture) return Quiddity.FUTURE;
        if (AsyncRuntime.IsScheduled) return Quiddity.SCHEDULED;
        return Test.Running ? Quiddity.RUNTEST_SYNC : Quiddity.SYNCHRONOUS;
    }

    internal static void Reset() { Scopes.Clear(); root = new Request(null); }

    internal static T Within<T>(Quiddity value, Func<T> body)
    {
        Scopes.Push(new Request(value));
        try { return body(); }
        finally { Scopes.Pop(); }
    }
}

public enum ParentJobResult { SUCCESS, UNHANDLED_EXCEPTION }

public interface Finalizer { void execute(FinalizerContext context); }

public interface FinalizerContext
{
    ID getAsyncApexJobId();
    Exception getException();
    string getRequestId();
    ParentJobResult getResult();
}

internal sealed class LocalFinalizerContext : FinalizerContext
{
    public ID JobId;
    public Exception Error;
    public string RequestId;
    public ID getAsyncApexJobId() => JobId;
    public Exception getException() => Error;
    public string getRequestId() => RequestId;
    public ParentJobResult getResult() => Error == null ? ParentJobResult.SUCCESS : ParentJobResult.UNHANDLED_EXCEPTION;
}

public partial class AsyncOptions
{
    public int? MaximumQueueableStackDepth { get; set; }
    public int? MinimumQueueableDelayInMinutes { get; set; }
}

public static class AsyncInfo
{
    public static int getCurrentQueueableStackDepth() => CorpusApiRuntime.QueueDepth > 0 ? CorpusApiRuntime.QueueDepth : throw new AsyncException("getCurrentQueueableStackDepth is not allowed outside a Queueable of Finalizer execution");
    public static int? getMaximumQueueableStackDepth() => Wide12CCompat.InQueue("getMaximumQueueableStackDepth", CorpusApiRuntime.MaxQueueDepth);
    public static bool hasMaxStackDepth() => Wide12CCompat.InQueue("hasMaxStackDepth", CorpusApiRuntime.MaxQueueDepth != null);
    public static int? getMinimumQueueableDelayInMinutes() => Wide12CCompat.InQueue("getMinimumQueueableDelayInMinutes", CorpusApiRuntime.ChainDelay);
}

public interface UninstallContext
{
    ID organizationId();
    ID uninstallerId();
}

public interface UninstallHandler { void onUninstall(UninstallContext context); }

internal sealed class LocalUninstallContext : UninstallContext
{
    public ID organizationId() => UserInfo.getOrganizationId();
    public ID uninstallerId() => UserInfo.getUserId();
}

public partial class System
{
    public static void attachFinalizer(Finalizer finalizer) => CorpusApiRuntime.Attach(finalizer);

    public static ID enqueueJob(Queueable job, AsyncOptions options)
    {
        if (options?.MaximumQueueableStackDepth is <= 0) throw new AsyncException("Maximum stack depth must be greater than zero.");
        return AsyncCompat.Enqueue(options, () => CorpusApiRuntime.EnqueueWith(options, () => EnqueueChained(job, options?.MinimumQueueableDelayInMinutes)));
    }
}

public static partial class UserInfo
{
    public static string getUsername() => getUserName();
    public static string getCurrentUvid() => null;
    public static bool hasPackageLicense(ID packageId) => true;
    public static bool isCurrentUserLicensedForPackage(ID packageId) => true;
}

public partial class Type
{
    public static Type forName(string namespaceName, string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return null;
        if (string.IsNullOrEmpty(namespaceName)) return forName(name);
        var simple = name.Contains('.') ? name.Substring(name.LastIndexOf('.') + 1) : name;
        if (string.Equals(namespaceName, "System", StringComparison.OrdinalIgnoreCase) || string.Equals(namespaceName, "Schema", StringComparison.OrdinalIgnoreCase))
        {
            var builtin = typeof(Type).Assembly.GetTypes().FirstOrDefault(t => t.IsPublic && !t.IsGenericType && string.Equals(t.Name, simple, StringComparison.OrdinalIgnoreCase));
            return builtin == null ? null : new Type(builtin, builtin.Name);
        }

        var nested = typeof(Type).Assembly.GetTypes().FirstOrDefault(t => t.IsNestedPublic &&
            string.Equals(t.DeclaringType.Name, namespaceName, StringComparison.OrdinalIgnoreCase) && string.Equals(t.Name, simple, StringComparison.OrdinalIgnoreCase));
        return nested == null ? null : new Type(nested, nested.DeclaringType.Name + "." + nested.Name);
    }

    public bool isAssignableFrom(Type sourceType) => Wide16CAssignable(this, sourceType) || sourceType != null && clrType != null && sourceType.clrType != null && (clrType.IsAssignableFrom(sourceType.clrType) || ApexCovariance.Assignable(sourceType.clrType, clrType));
    public override string ToString() => name;
    public string toString() => name;
}

public static partial class Test
{
    public static void calculatePermissionSetGroup(ID permissionSetGroupId) => calculatePermissionSetGroup(new List<string> { permissionSetGroupId });
    public static void calculatePermissionSetGroup(string permissionSetGroupId) => calculatePermissionSetGroup(new List<string> { permissionSetGroupId });
    public static void calculatePermissionSetGroup(IEnumerable<ID> ids) => calculatePermissionSetGroup(ids.Select(i => i?.ToString()).ToArray());

    public static void calculatePermissionSetGroup(IEnumerable<string> permissionSetGroupIds)
    {
        foreach (var text in permissionSetGroupIds ?? throw new NullPointerException("Argument cannot be null."))
        {
            var group = CorpusApiRuntime.Stored(DataCompatRuntime.AsId(text));
            if (group?.ApiName != "PermissionSetGroup") throw CorpusApiRuntime.BadGroupId(text);
            group.put("Status", "Updated");
            CorpusApiRuntime.AggregateGroupAccess(CorpusApiRuntime.GroupPermissionSet(group));
        }
    }

    public static void testUninstall(UninstallHandler handler) => handler?.onUninstall(new LocalUninstallContext());

}

public static partial class CorpusApiRuntime
{
    public static Func<ID, bool> IsDeletedHandler { get; set; }
    public static Action<ID> PurgeHandler { get; set; }

    private static AsyncOptions pendingOptions;
    private static bool inQueueable;
    private static Finalizer attached;
    private static int seeded;
    private static readonly HashSet<string> SeededFields = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, ID> Entities = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, ID> Access = new();

    internal static int QueueDepth;
    internal static int? MaxQueueDepth;

    public static void Reset()
    {
        AsyncCompat.Reset();
        Test.SoapMock = null;
        pendingOptions = null;
        inQueueable = false;
        attached = null;
        QueueDepth = 0;
        ChainDelay = null;
        Chains.Clear();
        MaxQueueDepth = null;
        seeded = 0;
        SeededFields.Clear();
        SeededParticles.Clear();
        SeededCalculated.Clear();
        Entities.Clear();
        Access.Clear();
        Request.Reset();
        EventBus.Reset();
        FlexQueue.Order.Clear();
        PlatformApi2Runtime.Reset();
    }

    internal static SObject Stored(ID id)
    {
        if (id == null) return null;
        try { return LocalDatabase.GetById(id); }
        catch (global::System.Exception) { return null; }
    }

    internal static IEnumerable<SObject> All(string type) =>
        (LocalDatabase.AllHandler?.Invoke(type) ?? Enumerable.Empty<SObject>()).Where(r => r != null && !IsDeleted(r.Id)).ToArray();

    internal static bool IsDeleted(ID id) => IsDeletedHandler?.Invoke(id) ?? Stored(id)?.IsDeleted == true;

    internal static void Purge(ID id)
    {
        if (PurgeHandler != null) PurgeHandler(id);
        else LocalDatabase.RemoveHandler?.Invoke(id);
    }

    // ---------- Queueables and finalizers ----------

    internal static ID EnqueueWith(AsyncOptions options, Func<ID> enqueue)
    {
        pendingOptions = options;
        try
        {
            return enqueue();
        }
        finally { pendingOptions = null; }
    }

    internal static void Attach(Finalizer finalizer)
    {
        if (!inQueueable) throw new HandledException("System.attachFinalizer(Finalizer) is not allowed in this context");
        if (attached != null) throw new HandledException("More than one Finalizer cannot be attached to same Async Apex Job");
        attached = finalizer ?? throw new NullPointerException("Argument cannot be null.");
    }

    internal static void RunQueueable(Queueable job, ID jobId)
    {
        var (outerDepth, outerMax, outerDelay, outerIn, outerAttached) = (QueueDepth, MaxQueueDepth, ChainDelay, inQueueable, attached);
        EnterChain(jobId);
        inQueueable = true;
        attached = null;
        try
        {
            Request.Within(Quiddity.QUEUEABLE, () =>
            {
                global::System.Exception failure = null;
                try { Wide15CCompat.RunQueueable(job, () => job.execute(new JobContext(jobId))); }
                catch (global::System.Exception error) when (attached != null) { failure = error; }
                inQueueable = false;
                var finalizer = attached;
                attached = null;
                if (finalizer != null)
                {
                    var context = new LocalFinalizerContext
                    {
                        JobId = jobId,
                        RequestId = Request.getCurrent().getRequestId(),
                        Error = failure == null ? null : ApexExceptions.Map(failure)
                    };
                    CorpusApiRuntime.InFinalizer = true;
                    AsyncRuntime.Settle(jobId, failure);
                try { Limits.Isolate(() => Request.Within(Quiddity.TRANSACTION_FINALIZER_QUEUEABLE, () => { finalizer.execute(context); return true; })); }
                finally { CorpusApiRuntime.InFinalizer = false; }
                }

                if (failure != null) global::System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
                return true;
            });
        }
        finally
        {
            (QueueDepth, MaxQueueDepth, ChainDelay, inQueueable, attached) = (outerDepth, outerMax, outerDelay, outerIn, outerAttached);
        }
    }

    internal static void RunBatch(object batch, ID jobId, Action body)
    {
        Wide15CCompat.RunBatch(batch, () => Request.Within(Quiddity.BATCH_APEX, () =>
        {
            if (batch is not Database.RaisesPlatformEvents)
            {
                try { body(); }
                catch (TargetInvocationException error) when (error.InnerException != null)
                {
                    global::System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(error.InnerException).Throw();
                }
                return true;
            }
            try { body(); }
            catch (global::System.Exception error)
            {
                while (error is TargetInvocationException { InnerException: { } inner }) error = inner;
                var apex = ApexExceptions.Map(error);
                var e = SchemaCatalog.NewSObject("BatchApexErrorEvent");
                e.put("AsyncApexJobId", jobId);
                e.put("DoesExceedJobScopeMaxLength", false);
                e.put("ExceptionType", apex.getTypeName());
                e.put("Message", apex.getMessage());
                e.put("StackTrace", apex.getStackTraceString());
                e.put("RequestId", Request.getCurrent().getRequestId());
                e.put("Phase", Wide6BCompat.BatchPhase ?? "EXECUTE");
                if (Wide6BCompat.BatchScope != null) e.put("JobScope", Wide6BCompat.BatchScope);
                EventBus.publish(e);
                global::System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(error).Throw();
            }

            return true;
        }));
    }

    // ---------- Derived fields ----------

    internal static void AfterSave(SObject record, ID id)
    {
        RecipesCompat.AfterSave(record, record.Id ?? id);
        Wide4CDerived.AfterSave(record, record.Id ?? id);
        AfterGroupSave(record, record.Id ?? id);
        switch (record.ApiName)
        {
            case "Event":
                var e = Stored(record.Id ?? id);
                if (e == null) return;
                var start = GeneratedFieldAccess.Stamp(e.GetStoredField("StartDateTime"));
                var activity = GeneratedFieldAccess.Stamp(e.GetStoredField("ActivityDateTime"));
                if (start == null && activity != null) e.put("StartDateTime", start = activity);
                else if (activity == null && start != null) e.put("ActivityDateTime", activity = start);
                if (start == null) return;
                if (e.GetStoredField("ActivityDate") == null) e.put("ActivityDate", start.date());
                var end = GeneratedFieldAccess.Stamp(e.GetStoredField("EndDateTime"));
                var minutes = GeneratedFieldAccess.Int(e.GetStoredField("DurationInMinutes"));
                if (end == null && minutes != null) e.put("EndDateTime", start.addMinutes(minutes.Value));
                else if (minutes == null && end != null) e.put("DurationInMinutes", (int)((end.getTime() - start.getTime()) / 60000));
                return;
            case "PermissionSetAssignment":
                var group = Stored(DataCompatRuntime.AsId(record.GetStoredField("PermissionSetGroupId")));
                var assignment = group == null ? null : Stored(record.Id ?? id);
                if (assignment != null && assignment.GetStoredField("PermissionSetId") == null) assignment.put("PermissionSetId", GroupPermissionSet(group));
                return;
        }
    }

    internal static ID GroupPermissionSet(SObject group)
    {
        var existing = All("PermissionSet").FirstOrDefault(p => DataCompatRuntime.AsId(p.GetStoredField("PermissionSetGroupId")) == group.Id);
        if (existing != null) return existing.Id;
        var set = SchemaCatalog.NewSObject("PermissionSet");
        set.put("Name", group.GetStoredField("DeveloperName") ?? "Group");
        set.put("Label", group.GetStoredField("MasterLabel") ?? "Group");
        set.put("Type", "Group");
        set.put("PermissionSetGroupId", group.Id);
        return Database.insert(set).getId();
    }

    internal static void ExpandPermissionGroup(ID permissionSet, HashSet<string> assigned)
    {
        var muting = MutingSets(permissionSet);
        if (muting.Count > 0) { AggregateGroupAccess(GroupPermissionSet(Stored(DataCompatRuntime.AsId(Stored(permissionSet).GetStoredField("PermissionSetGroupId"))))); return; }
        foreach (var member in GroupMembers(permissionSet)) assigned.Add(member.to15());
    }

    // Permission sets bundled by the group that an aggregate permission set represents.
    internal static IEnumerable<ID> GroupMembers(ID permissionSet)
    {
        var group = DataCompatRuntime.AsId(Stored(permissionSet)?.GetStoredField("PermissionSetGroupId"));
        if (group == null) yield break;
        foreach (var component in All("PermissionSetGroupComponent"))
        {
            if (DataCompatRuntime.AsId(component.GetStoredField("PermissionSetGroupId")) == group && DataCompatRuntime.AsId(component.GetStoredField("PermissionSetId")) is { } member)
                yield return member;
        }
    }

    // ---------- Lazily materialized describe objects ----------

    private static SObject Store(string type, params (string Field, object Value)[] values)
    {
        var record = SchemaCatalog.NewSObject(type);
        record.Id = ID.valueOf(SchemaCatalog.GetType(type).getKeyPrefix() + "9" + (++seeded).ToString("00000000000"));
        foreach (var (field, value) in values) record.put(field, value);
        LocalDatabase.StoreHandler(record);
        return record;
    }

    private static string Developer(string name) => name.Contains("__") ? name.Substring(0, name.IndexOf("__", StringComparison.Ordinal)) : name;

    internal static ID EntityId(string name)
    {
        SeedEntities();
        return Entities.GetValueOrDefault(name);
    }

    private static void SeedEntities()
    {
        foreach (var type in SchemaCatalog.AllTypes())
        {
            var d = type.getDescribe();
            var name = d.getName();
            if (Entities.ContainsKey(name) || name is "SObject" or "AggregateResult") continue;
            Entities[name] = Store("EntityDefinition",
                ("DurableId", name), ("QualifiedApiName", name), ("DeveloperName", Developer(name)), ("Name", name),
                ("MasterLabel", d.getLabel()), ("Label", d.getLabel()), ("PluralLabel", d.getLabelPlural()), ("KeyPrefix", d.getKeyPrefix()),
                ("IsCustomizable", true), ("IsCustomSetting", d.isCustomSetting()), ("IsQueryable", true), ("IsSearchable", true),
                ("IsTriggerable", true), ("IsApexTriggerable", true), ("IsIdEnabled", true), ("IsRetrieveable", true),
                ("InternalSharingModel", SharingRuntime.ModelName(name)), ("ExternalSharingModel", SharingRuntime.ExternalModelName(name)), ("IsEverCreatable", true), ("IsEverUpdatable", true), ("IsEverDeletable", true), ("IsDeprecatedAndHidden", false)).Id;
        }
    }

    private static readonly Regex Quoted = new(@"'([^']+)'", RegexOptions.Compiled);

    private static IEnumerable<string> Literals(string soql, Map<string, object> binds)
    {
        foreach (Match m in Quoted.Matches(soql)) yield return m.Groups[1].Value;
        if (binds == null) yield break;
        foreach (var value in binds.Values)
        {
            if (value is IEnumerable many and not string) { foreach (var item in many) if (item != null) yield return item.ToString(); }
            else if (value != null) yield return value.ToString();
        }
    }

    // Ids named by one filter of a UserRecordAccess query.
    private static HashSet<ID> AccessTargets(string soql, Map<string, object> binds, string field = "RecordId")
    {
        var found = new HashSet<ID>();
        var m = Regex.Match(soql, @"\b" + field + @"\s*(?:=|\bIN\b)\s*(:\s*[\w.]+|\([^)]*\)|'[^']*')", RegexOptions.IgnoreCase);
        if (!m.Success) return found;
        var operand = m.Groups[1].Value;
        Map<string, object> only = null;
        if (operand.StartsWith(':') && binds != null)
        {
            var key = operand.Substring(1).Trim();
            only = new Map<string, object>();
            foreach (var pair in binds) if (string.Equals(pair.Key, key, StringComparison.OrdinalIgnoreCase)) only.put(pair.Key, pair.Value);
        }
        foreach (var literal in Literals(operand, only))
        {
            try { if (DataCompatRuntime.AsId(literal) is { } id) found.Add(id); }
            catch (global::System.Exception) { }
        }
        return found;
    }

    private static readonly Regex FieldsSubquery = new(@"\bFROM\s+Fields\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex CalculatedOnly = new(@"\bIsCalculated\s*=\s*true\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly HashSet<string> SeededCalculated = new(StringComparer.OrdinalIgnoreCase);

    private static List<string> Owners(string soql, Map<string, object> binds)
    {
        var owners = new List<string>();
        var like = Regex.IsMatch(soql, @"\bLIKE\b", RegexOptions.IgnoreCase);
        foreach (var literal in Literals(soql, binds))
        {
            if (like && literal.Contains('%') && literal.Trim('%', '_').Length >= 3)
            {
                var pattern = new Regex("^" + Regex.Escape(literal).Replace("%", ".*").Replace("_", ".") + "$", RegexOptions.IgnoreCase);
                foreach (var match in Entities.Keys.Where(k => pattern.IsMatch(k)).Take(20)) owners.Add(match);
                continue;
            }
            var owner = Entities.ContainsKey(literal) ? literal : Entities.FirstOrDefault(p => p.Value.to15() == (literal.Length > 15 ? literal.Substring(0, 15) : literal)).Key;
            if (owner == null && !literal.Contains("__")) owner = Entities.ContainsKey(literal + "__c") ? literal + "__c" : null;
            if (owner != null) owners.Add(owner);
        }
        return owners;
    }

    private static void SeedFields(string owner, bool calculatedOnly = false)
    {
        if (SeededFields.Contains(owner)) return;
        var partial = SeededCalculated.Contains(owner);
        if (calculatedOnly) { if (!SeededCalculated.Add(owner)) return; }
        else SeededFields.Add(owner);
        foreach (var token in SchemaCatalog.GetType(owner).fields.getMap().Values)
        {
            var f = token.getDescribe();
            if (calculatedOnly && !f.isCalculated() || partial && f.isCalculated()) continue;
            Store("FieldDefinition", ("DurableId", owner + "." + f.getName()), ("QualifiedApiName", f.getName()), ("DeveloperName", Developer(f.getName())),
                ("EntityDefinitionId", Entities[owner]), ("MasterLabel", f.getLabel()), ("Label", f.getLabel()), ("Length", f.getLength()),
                ("DataType", f.getType().ToString()), ("IsCalculated", f.isCalculated()), ("IsNameField", f.isNameField()), ("IsNillable", f.isNillable()),
                ("Scale", f.getScale()), ("IsApiFilterable", f.isFilterable()), ("IsApiSortable", f.isSortable()), ("IsApiGroupable", f.isGroupable()),
                ("RelationshipName", f.getRelationshipName()));
        }
    }

    public static void Prepare(string soql, Map<string, object> binds)
    {
        if (soql == null || LocalDatabase.StoreHandler == null) return;
        RecipesCompat.Prepare(soql);
        StandardRecordDefaults.PrepareDerived(soql);
        DuplicateRuleRuntime.Prepare(soql);
        SetupMetadata.Prepare(soql);
        SharingRuntime.Prepare(soql);
        StatusRows.Prepare(soql);
        AssignmentRuleRuntime.Prepare(soql);
        PrepareParticles(soql, binds);
        if (soql.IndexOf("Definition", StringComparison.OrdinalIgnoreCase) < 0 && soql.IndexOf("UserRecordAccess", StringComparison.OrdinalIgnoreCase) < 0) return;
        switch (DataCompatRuntime.FromObject(soql)?.ToLowerInvariant())
        {
            case "entitydefinition":
                SeedEntities();
                if (FieldsSubquery.IsMatch(DataCompatRuntime.Mask(soql)))
                {
                    var owners = Owners(soql, binds);
                    if (owners.Count > 0) foreach (var owner in owners) SeedFields(owner);
                    else if (CalculatedOnly.IsMatch(soql)) foreach (var owner in Entities.Keys) SeedFields(owner, true);
                    else foreach (var owner in Entities.Keys) SeedFields(owner);
                }
                break;
            case "fielddefinition":
                SeedEntities();
                foreach (var owner in Owners(soql, binds)) SeedFields(owner);
                break;
            case "userrecordaccess":
                var ids = Literals(soql, binds).Select(l => DataCompatRuntime.AsId(l)).Where(i => i != null).Distinct().ToArray();
                var targets = AccessTargets(soql, binds);
                var users = ids.Where(i => i.to15().StartsWith("005", StringComparison.Ordinal) && (!targets.Contains(i) || AccessTargets(soql, binds, "UserId").Contains(i))).ToArray();
                if (users.Length == 0) users = new[] { UserInfo.getUserId() };
                foreach (var user in users)
                {
                    var grant = SecurityRuntime.ForUser(user);
                    var viewer = grant == null ? null : new SharingRuntime.Viewer(user, grant) { UserMode = true };
                    foreach (var id in ids.Where(i => !users.Contains(i) || targets.Contains(i)))
                    {
                        if (IsDeleted(id)) { if (targets.Contains(id)) NoAccess(user, id); else RevokeAccess(user, id); continue; }
                        if (Stored(id) is not { } record) { if (targets.Contains(id)) NoAccess(user, id); continue; }
                        if (Wide19DAccess(user, id, record, grant)) continue;
                        var crud = SecurityRuntime.ObjectAccess(grant, record.ApiName);
                        // Every user can read their own User record.
                        var read = crud.HasFlag(Crud.Read) || id == user;
                        var edit = crud.HasFlag(Crud.Edit);
                        // User records can only be deactivated, never deleted or transferred.
                        var userRecord = id.to15().StartsWith("005", StringComparison.Ordinal);
                        var delete = !userRecord && crud.HasFlag(Crud.Delete);
                        var all = !userRecord && (grant == null || crud.HasFlag(Crud.ModifyAll));
                        var transfer = all;
                        if (viewer != null && !userRecord)
                        {
                            var shared = viewer.Of(record);
                            read &= shared >= ShareLevel.Read;
                            edit &= shared >= ShareLevel.Edit;
                            delete &= shared >= ShareLevel.Delete;
                            all |= shared == ShareLevel.All && read && edit && delete;
                            transfer = all || (edit && shared is ShareLevel.Transfer or ShareLevel.All);
                            // UserRecordAccess reports transfer access with HasDeleteAccess set.
                            delete |= transfer && crud.HasFlag(Crud.Delete);
                        }
                        var level = all ? "All" : transfer ? "Transfer" : delete ? "Delete" : edit ? "Edit" : read ? "Read" : "None";
                        var values = new (string, object)[] { ("UserId", user), ("RecordId", id.ToString()), ("HasReadAccess", read), ("HasEditAccess", edit),
                            ("HasDeleteAccess", delete), ("HasTransferAccess", transfer), ("HasAllAccess", all), ("MaxAccessLevel", level) };
                        if (Access.TryGetValue(user.to15() + id.to15(), out var row) && Stored(row) is { } existing)
                        {
                            foreach (var (field, value) in values) existing.put(field, value);
                        }
                        else Access[user.to15() + id.to15()] = Store("UserRecordAccess", values).Id;
                    }
                }
                break;
        }
    }
}
