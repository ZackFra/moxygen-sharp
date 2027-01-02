namespace Apex.System;

// Test.* and System.runAs behavior observed on a Salesforce org.
public static partial class Test
{
    private static List<ID> fixedSource;

    // The org reads the caller's list when a search runs.
    internal static List<ID> FixedIds => fixedSource == null || FixedSearchResults == null ? FixedSearchResults : Distinct(fixedSource);

    private static List<ID> Distinct(IEnumerable<ID> ids) => ids == null ? null : new List<ID>(ids.Where(id => id != null).Distinct());

    private static void Fix(List<ID> ids) { fixedSource = ids; FixedSearchResults = Distinct(ids); }

    private static T Script<T>(T script, string method) where T : class => script ?? throw new NullPointerException($"Null script passed into Test.{method}()");

    private static bool Gone(ID id) => CorpusApiRuntime.Stored(id) == null || CorpusApiRuntime.IsDeletedHandler != null && CorpusApiRuntime.IsDeleted(id);

    private static void AsAutoProcess(Action run)
    {
        using (SecurityRuntime.RunAsAutomatedProcess()) run();
    }
}

public static partial class StaticDataLoader
{
    private static void CheckCalculated(string owner, string resource, int line, string header, string text)
    {
        if (text.Length == 0 || !owner.EndsWith("__c", StringComparison.OrdinalIgnoreCase)) return;
        if (SoqlCompat.Field(owner, header) is { } field && field.isCalculated() && !field.IsRollup())
            throw new StringException($"Error in CSV resource '{resource}' line {line}: Cannot set the value of a calculated field");
    }

    private static SObjectException LoadFailure(DmlException e)
    {
        var text = e.getDmlMessage(0) ?? "";
        if (e.getDmlType(0) == "INVALID_OR_NULL_FOR_RESTRICTED_PICKLIST" && text.IndexOf("bad value", StringComparison.Ordinal) is > 0 and var at) text = text[at..];
        return new SObjectException(text);
    }

    // Loaded rows come back with the values stored for them, including defaults and computed fields.
    private static void FillComputed(SObject row, SObject stored)
    {
        var custom = Wide16CDescribe.IsDeclared(row.ApiName);
        foreach (var (name, value) in stored.RawFields)
        {
            if (value == null || SecurityRuntime.AuditFields.Contains(name, StringComparer.OrdinalIgnoreCase) || name.Equals("OwnerId", StringComparison.OrdinalIgnoreCase) || !(custom || name.EndsWith("__c", StringComparison.OrdinalIgnoreCase))) continue;
            if (SoqlCompat.Field(row.ApiName, name) == null) continue;
            row.FlatFields[name] = value;
        }
        if (custom || SchemaCatalog.HasStandardCustomFields(row.ApiName)) FormulaRuntime.Apply(row);
    }
}

public partial class Database
{
    internal static bool HoldsSavepoint => UserSavepoints.Count > 0;
}

internal static partial class StandardRecordDefaults
{
    internal static Database.Error UnsavedUser(SObject user) => MissingUserFields(user);
}

public static partial class SecurityRuntime
{
    internal static IDisposable RunAsVersion(Version version) =>
        version == null ? throw new NullPointerException("Argument 1 cannot be null") : new Scope(() => { });

    private static void CheckRunAsUser(SObject user)
    {
        if (user.ApiName != "User" || CorpusApiRuntime.IsDeletedHandler == null) return;
        if (user.Id == null)
        {
            if (user.Peek("ProfileId") == null && !user.HasAssignedParents && StandardRecordDefaults.UnsavedUser(user) is { } missing)
            {
                Limits.recordDml(1);
                throw TriggerDispatcher.DmlFailure("insert", 0, null, missing);
            }
            return;
        }
        CheckActive(user.Id);
    }

    private static void CheckActive(ID id)
    {
        if (id != null && id != DefaultUserId && Stored(id)?.GetStoredField("IsActive") is { } active && GeneratedFieldAccess.Flag(active) == false)
            throw new TypeException("System.runAs can only be used with an active user");
    }
}
