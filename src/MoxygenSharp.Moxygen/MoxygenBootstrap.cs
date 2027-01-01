using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Apex.SObjects;
using Apex.System;
using Moxygen;

namespace MoxygenSharp.Moxygen;

public static class MoxygenBootstrap
{
    private static bool initialized;
    private static bool staticResourcesLoaded;
    private static bool organizationLoaded;
    private static bool metadataSeeded;

    public static void Reset()
    {
        initialized = false;
        staticResourcesLoaded = false;
        organizationLoaded = false;
        ClearStaticCollection(typeof(DataStore), "mockRecords");
        ClearStaticCollection(typeof(DataStore), "deletedRecords");
        ClearStaticCollection(typeof(Selector), "queries");
        ClearStaticCollection(typeof(Selector), "aggregateQueries");
        ClearStaticCollection(typeof(Selector), "countQueries");
        ClearStaticCollection(typeof(Selector), "callMap");
        SetStaticField(typeof(Selector), "wasCalled", false);
        SetStaticField(typeof(fflib_IDGenerator), "fakeIdCount", 0);
        SetStaticField(typeof(OrganizationSingleton), "org", null);
        Limits.reset();
        TriggerDispatcher.ResetContext();
        AsyncRuntime.Reset();
        Test.CalloutMock = null;
        Messaging.reset();
        Test.FixedSearchResults = null;
        metadataSeeded = false;
        Initialize();
    }

    public static void Initialize()
    {
        if (initialized)
        {
            return;
        }

        Test.Running = true;
        if (!ORM.isUnitTest_m())
        {
            throw new InvalidOperationException("Moxygen must start in unit-test mode so DML and SOQL use the in-memory database.");
        }

        LocalDatabase.QueryHandler = (query, binds) =>
        {
            PrepareQuery(query);
            binds = NormalizeBinds(binds);
            var rows = binds == null || binds.size() == 0
                ? MockDatabase.query(query)
                : MockDatabase.queryWithBinds(query, binds, Apex.System.System.AccessLevel.SYSTEM_MODE);
            FormulaRuntime.Apply(rows);
            return rows;
        };
        LocalDatabase.AggregateHandler = (query, binds) =>
        {
            PrepareQuery(query);
            binds = NormalizeBinds(binds);
            var aggregates = binds == null || binds.size() == 0
                ? MockDatabase.aggregateQuery(query)
                : MockDatabase.aggregateQueryWithBinds(query, binds, Apex.System.System.AccessLevel.SYSTEM_MODE);
            var results = new List<AggregateResult>();
            foreach (var aggregate in aggregates ?? new List<Aggregate>())
            {
                var result = new AggregateResult();
                if (aggregate?.data != null)
                {
                    foreach (var field in aggregate.data)
                    {
                        result.put(field.Key, field.Value);
                    }
                }

                results.add(result);
            }

            return results;
        };
        LocalDatabase.CountHandler = (query, binds) =>
        {
            PrepareQuery(query);
            binds = NormalizeBinds(binds);
            return binds == null || binds.size() == 0
                ? MockDatabase.countQuery(query)
                : MockDatabase.countQueryWithBinds(query, binds, Apex.System.System.AccessLevel.SYSTEM_MODE);
        };
        LocalDatabase.InsertHandler = (records, allOrNone) => MockDatabase.doInsert(records, allOrNone);
        LocalDatabase.UpdateHandler = (records, allOrNone) => MockDatabase.doUpdate(records, allOrNone);
        LocalDatabase.UpsertHandler = (records, allOrNone) => MockDatabase.doUpsert(records, null, allOrNone);
        LocalDatabase.DeleteHandler = (records, allOrNone) => MockDatabase.doDelete(records, allOrNone);
        LocalDatabase.UndeleteHandler = (records, allOrNone) => MockDatabase.doUndelete(records, allOrNone);
        LocalDatabase.GetByIdHandler = id => DataStore.getById(id);
        LocalDatabase.SetSavepointHandler = CaptureSavepoint;
        LocalDatabase.RollbackHandler = RestoreSavepoint;
        LocalDatabase.SeedStandardPricebookHandler = SeedStandardPricebook;
        LocalDatabase.SetCreatedDateHandler = (id, created) =>
        {
            var record = DataStore.getById(id);
            record?.put("CreatedDate", created);
        };

        initialized = true;
        if (!metadataSeeded)
        {
            CustomMetadataStore.Seed();
            metadataSeeded = true;
        }
    }

    private static void SeedStandardPricebook()
    {
        var id = ID.valueOf("01s000000000001");
        var records = DataStore.getAllBySot(Pricebook2.SObjectType);
        if (records != null && records.containsKey(id))
        {
            return;
        }

        DataStore.put(new Pricebook2
        {
            Id = id,
            Name = "Standard Price Book",
            IsActive = true,
            IsStandard = true
        });
    }

    private static Savepoint CaptureSavepoint()
    {
        var snapshot = new StoreSnapshot();
        foreach (var sot in DataStore.mockRecords.keySet())
        {
            var records = DataStore.mockRecords.get(sot);
            if (records == null)
            {
                continue;
            }

            foreach (var id in records.keySet())
            {
                var record = records.get(id);
                snapshot.Records.Add((sot, id, record?.clone(true, true, true, false)));
            }
        }

        foreach (var id in DataStore.deletedRecords)
        {
            snapshot.Deleted.Add(id);
        }

        return new Savepoint { State = snapshot };
    }

    private static void RestoreSavepoint(Savepoint savepoint)
    {
        if (savepoint?.State is not StoreSnapshot snapshot)
        {
            return;
        }

        DataStore.mockRecords.clear();
        DataStore.deletedRecords.clear();
        foreach (var item in snapshot.Records)
        {
            if (item.Record != null)
            {
                DataStore.put(item.Record);
            }
        }

        foreach (var id in snapshot.Deleted)
        {
            DataStore.deletedRecords.add(id);
        }
    }

    private sealed class StoreSnapshot
    {
        public List<(SObjectType Type, ID Id, SObject Record)> Records { get; } = new();
        public List<ID> Deleted { get; } = new();
    }

    private static void PrepareQuery(string query)
    {
        if (query != null && query.Contains("StaticResource", StringComparison.OrdinalIgnoreCase))
        {
            LoadStaticResources();
        }

        if (query != null && query.Contains("Organization", StringComparison.OrdinalIgnoreCase))
        {
            LoadOrganization();
        }
    }

    private static void LoadOrganization()
    {
        if (organizationLoaded)
        {
            return;
        }

        var organization = new Organization();
        organization.Id = ID.valueOf("00D000000000001");
        organization.put("Name", "Moxygen Sharp");
        organization.FiscalYearStartMonth = 1;
        MockDatabase.doMockInsert(organization);
        organizationLoaded = true;
    }

    private static Map<string, object> NormalizeBinds(Map<string, object> binds)
    {
        if (binds == null || binds.size() == 0)
        {
            return binds;
        }

        var normalized = new Map<string, object>();
        foreach (var key in binds.keySet())
        {
            normalized.put(key?.ToLowerInvariant(), NormalizeBindValue(binds.get(key)));
        }

        return normalized;
    }

    private static object NormalizeBindValue(object value)
    {
        if (value is string || value is not System.Collections.IEnumerable enumerable)
        {
            return value;
        }

        var list = new List<object>();
        foreach (var item in enumerable)
        {
            list.add(item);
        }

        return list;
    }

    private static void LoadStaticResources()
    {
        if (staticResourcesLoaded)
        {
            return;
        }

        var directory = FindStaticResourceDirectory();
        if (directory == null)
        {
            return;
        }

        var index = 1;
        foreach (var file in Directory.GetFiles(directory, "*.json").OrderBy(path => path, StringComparer.Ordinal))
        {
            var resource = new StaticResource();
            resource.Name = Path.GetFileNameWithoutExtension(file);
            resource.Body = Blob.valueOf(File.ReadAllText(file));
            resource.Id = ID.valueOf("081" + index.ToString("000000000000"));
            MockDatabase.doMockInsert(resource);
            index++;
        }

        staticResourcesLoaded = true;
    }

    private static string FindStaticResourceDirectory()
    {
        var starts = new[]
        {
            AppContext.BaseDirectory,
            Directory.GetCurrentDirectory()
        };

        foreach (var start in starts)
        {
            var current = new DirectoryInfo(start);
            while (current != null)
            {
                var candidate = Path.Combine(current.FullName, "apex", "moxygen", "staticresources");
                if (Directory.Exists(candidate))
                {
                    return candidate;
                }

                var outputCandidate = Path.Combine(current.FullName, "staticresources");
                if (Directory.Exists(outputCandidate) && Directory.GetFiles(outputCandidate, "*.json").Length > 0)
                {
                    return outputCandidate;
                }

                current = current.Parent;
            }
        }

        return null;
    }

    private static void ClearStaticCollection(global::System.Type type, string fieldName)
    {
        var field = type.GetField(fieldName, BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
        var value = field?.GetValue(null);
        value?.GetType().GetMethod("clear")?.Invoke(value, null);
    }

    private static void SetStaticField(global::System.Type type, string fieldName, object value)
    {
        var field = type.GetField(fieldName, BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
        field?.SetValue(null, value);
    }
}
