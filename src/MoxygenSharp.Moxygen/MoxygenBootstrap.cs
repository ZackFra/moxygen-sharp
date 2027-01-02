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
    private static bool profileLoaded;
    private static bool userRoleLoaded;
    private static bool userLoaded;
    private static bool metadataSeeded;
    private static bool apexClassesLoaded;
    private static bool apexTriggersLoaded;
    private static bool apexPagesLoaded;
    private static bool userLicenseLoaded;
    private static bool businessHoursLoaded;
    private static bool recordTypesLoaded;
    private static bool customPermissionsLoaded;
    private static readonly System.Collections.Generic.Dictionary<string, ID> ApexClassIds = new(StringComparer.OrdinalIgnoreCase);

    public static void Reset()
    {
        initialized = false;
        staticResourcesLoaded = false;
        organizationLoaded = false;
        profileLoaded = false;
        userRoleLoaded = false;
        userLoaded = false;
        apexClassesLoaded = false;
        apexTriggersLoaded = false;
        apexPagesLoaded = false;
        userLicenseLoaded = false;
        businessHoursLoaded = false;
        recordTypesLoaded = false;
        customPermissionsLoaded = false;
        ApexClassIds.Clear();
        ClearStaticCollection(typeof(DataStore), "mockRecords");
        ClearStaticCollection(typeof(DataStore), "deletedRecords");
        ClearStaticCollection(typeof(Selector), "queries");
        ClearStaticCollection(typeof(Selector), "aggregateQueries");
        ClearStaticCollection(typeof(Selector), "countQueries");
        ClearStaticCollection(typeof(Selector), "callMap");
        SetStaticField(typeof(Selector), "wasCalled", false);
        SetStaticField(typeof(fflib_IDGenerator), "fakeIdCount", 0);
        SetStaticField(typeof(OrganizationSingleton), "org", null);
        Limits.ResetTransaction();
        TriggerDispatcher.ResetContext();
        AsyncRuntime.Reset();
        RestContext.request = null;
        RestContext.response = null;
        Cache.Reset();
        Test.CalloutMock = null;
        Messaging.reset();
        Test.FixedSearchResults = null;
        CustomPermissionRuntime.Reset();
        SecurityRuntime.Reset();
        Approval.ResetLocks();
        ApexPages.ResetState();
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
            return binds == null || binds.size() == 0
                ? MockDatabase.query(query)
                : MockDatabase.queryWithBinds(query, binds, Apex.System.System.AccessLevel.SYSTEM_MODE);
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
        LocalDatabase.InsertHandler = (records, allOrNone) => { TruncateNames(records); return DefaultNames(MockDatabase.doInsert(records, allOrNone)); };
        LocalDatabase.UpdateHandler = (records, allOrNone) => { LoadUserForDml(records); TruncateNames(records); return MockDatabase.doUpdate(records, allOrNone); };
        LocalDatabase.UpsertHandler = (records, allOrNone) => { LoadUserForDml(records); TruncateNames(records); return DefaultNames(MockDatabase.doUpsert(records, null, allOrNone)); };
        LocalDatabase.DeleteHandler = (records, allOrNone) => MockDatabase.doDelete(records, allOrNone);
        LocalDatabase.UndeleteHandler = (records, allOrNone) => MockDatabase.doUndelete(records, allOrNone);
        LocalDatabase.GetByIdHandler = id =>
        {
            // Formula and relationship reads load RecordType by id without a
            // RecordType query, so seed those setup rows before the lookup.
            if (id != null && id.ToString().StartsWith("012", StringComparison.Ordinal))
            {
                SeedRecordTypes();
            }

            if (id != null && id.ToString().StartsWith("04", StringComparison.Ordinal))
            {
                ApprovalRuntime.Seed();
            }

            if (id != null && SchemaCatalog.TypeFromId(id) == null) return null;
            if (!userLoaded && id != null && id == SecurityRuntime.DefaultUserId) LoadCurrentUser();
            var type = id == null ? null : SchemaCatalog.TypeFromId(id);
            if (type != null && DataStore.getAllBySot(type) == null) return null;
            if (type != null && id.ToString().StartsWith("00a", StringComparison.Ordinal)) return DataStore.getAllBySot(type).get(id);
            return DataStore.getById(id);
        };
        LocalDatabase.StoreHandler = record => DataStore.put(record);
        LocalDatabase.RemoveHandler = id => DataStore.getAllBySot(SchemaCatalog.TypeFromId(id))?.remove(id);
        LocalDatabase.AllHandler = name =>
        {
            if (string.Equals(name, "User", StringComparison.OrdinalIgnoreCase))
            {
                if (userLoaded && FindStoredRecord(User.SObjectType, SecurityRuntime.DefaultUserId) == null)
                {
                    userLoaded = false;
                }

                LoadCurrentUser();
            }

            return DataStore.getAllBySot(SchemaCatalog.GetType(name))?.values() ?? new List<SObject>();
        };
        LocalDatabase.SetSavepointHandler = CaptureSavepoint;
        LocalDatabase.RollbackHandler = RestoreSavepoint;
        LocalDatabase.SeedStandardPricebookHandler = SeedStandardPricebook;
        LocalDatabase.SetCreatedDateHandler = (id, created) =>
        {
            var record = DataStore.getById(id);
            record?.put("CreatedDate", created);
        };

        initialized = true;
        DataCompatBridge.Install(PrepareQuery);
        CorpusApiBridge.Install();
        LocalDatabase.QueryHandler = SecurityRuntime.Engine(LocalDatabase.QueryHandler);
        LocalDatabase.CountHandler = SecurityRuntime.Engine(LocalDatabase.CountHandler);
        LocalDatabase.AggregateHandler = SecurityRuntime.Engine(LocalDatabase.AggregateHandler);
        LocalDatabase.InsertHandler = SecurityRuntime.Engine(LocalDatabase.InsertHandler);
        LocalDatabase.UpdateHandler = SecurityRuntime.Engine(LocalDatabase.UpdateHandler);
        LocalDatabase.UpsertHandler = SecurityRuntime.Engine(LocalDatabase.UpsertHandler);
        LocalDatabase.DeleteHandler = SecurityRuntime.Engine(LocalDatabase.DeleteHandler);
        LocalDatabase.UndeleteHandler = SecurityRuntime.Engine(LocalDatabase.UndeleteHandler);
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
                snapshot.Records.Add((sot, id, record?.CopyRecord()));
            }
        }

        foreach (var id in DataStore.deletedRecords)
        {
            snapshot.Deleted.Add(id);
        }

        snapshot.Locked.AddRange(Approval.SnapshotLocks());
        snapshot.Cascaded = DataCompatRuntime.Snapshot();
        snapshot.Counters = AutoNumberState.Capture();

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

        Approval.RestoreLocks(snapshot.Locked);
        DataCompatRuntime.Restore(snapshot.Cascaded);
        AutoNumberState.Restore(snapshot.Counters);
    }

    private sealed class StoreSnapshot
    {
        public List<(SObjectType Type, ID Id, SObject Record)> Records { get; } = new();
        public List<ID> Deleted { get; } = new();
        public List<ID> Locked { get; } = new();
        public object Cascaded;
        public object Counters;
    }

    private static void PrepareQuery(string query)
    {
        if (SecurityRuntime.PrepareQuery(query)) { LoadProfile(); SecurityRuntime.FillUserPermissions(query); SecurityRuntime.PrepareProfileAssignments(query); SecurityRuntime.FillAssignmentState(query); SecurityRuntime.FillPrincipalAccess(query); SecurityRuntime.FillClassAccess(query); }
        SharingRuntime.FillRoleGroups(query);
        if (query != null && query.Contains("Process", StringComparison.OrdinalIgnoreCase))
        {
            ApprovalRuntime.Seed();
        }

        if (query != null && query.Contains("StaticResource", StringComparison.OrdinalIgnoreCase))
        {
            LoadStaticResources();
        }

        if (query != null && query.Contains("Organization", StringComparison.OrdinalIgnoreCase))
        {
            LoadOrganization();
        }

        if (query != null && query.Contains("Profile", StringComparison.OrdinalIgnoreCase))
        {
            LoadProfile();
        }

        if (query != null && query.Contains("UserRole", StringComparison.OrdinalIgnoreCase))
        {
            LoadUserRole();
        }

        if (query != null && IsCurrentUserQuery(query))
        {
            LoadCurrentUser();
        }

        if (!userLoaded && query != null && query.Contains("By.", StringComparison.OrdinalIgnoreCase)) LoadCurrentUser();

        if (query != null && (query.Contains("ApexClass", StringComparison.OrdinalIgnoreCase) ||
                              query.Contains("AsyncApexJob", StringComparison.OrdinalIgnoreCase)))
        {
            SeedApexClasses();
        }

        if (query != null && query.Contains("ApexTrigger", StringComparison.OrdinalIgnoreCase))
        {
            SeedApexTriggers();
        }

        if (query != null && query.Contains("ApexPage", StringComparison.OrdinalIgnoreCase))
        {
            SeedApexPages();
        }

        if (query != null && query.Contains("AsyncApexJob", StringComparison.OrdinalIgnoreCase))
        {
            SyncAsyncJobs();
        }

        if (query != null && (query.Contains("CronTrigger", StringComparison.OrdinalIgnoreCase) ||
                              query.Contains("CronJobDetail", StringComparison.OrdinalIgnoreCase)))
        {
            SyncCronTriggers();
        }

        if (query != null && query.Contains("UserLicense", StringComparison.OrdinalIgnoreCase))
        {
            SeedUserLicense();
            SecurityRuntime.FillLicenses(ID.valueOf("100000000000001"));
        }

        if (query != null && query.Contains("BusinessHours", StringComparison.OrdinalIgnoreCase))
        {
            SeedBusinessHours();
        }

        if (query != null && IsRecordTypeQuery(query))
        {
            SeedRecordTypes();
        }

        if (query != null && query.Contains("CustomPermission", StringComparison.OrdinalIgnoreCase))
        {
            SeedCustomPermissions();
        }
    }

    private static void SeedCustomPermissions()
    {
        if (customPermissionsLoaded)
        {
            return;
        }

        var permissions = new System.Collections.Generic.Dictionary<string, DiscoveredCustomPermission>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in FindApexFiles("*.customPermission-meta.xml"))
        {
            var discovered = ParseCustomPermission(file);
            if (discovered != null && !string.IsNullOrWhiteSpace(discovered.DeveloperName))
            {
                permissions[discovered.DeveloperName] = discovered;
            }
        }

        foreach (var (name, declared) in CustomPermissionRuntime.Declarations)
            permissions.TryAdd(name, new DiscoveredCustomPermission { DeveloperName = name, Label = declared.Label, Description = declared.Description });

        if (!permissions.ContainsKey("CoverageAccess"))
        {
            permissions["CoverageAccess"] = new DiscoveredCustomPermission
            {
                DeveloperName = "CoverageAccess",
                Label = "Coverage Access"
            };
        }

        var index = 1;
        foreach (var permission in permissions.Values.OrderBy(item => item.DeveloperName, StringComparer.OrdinalIgnoreCase))
        {
            var label = string.IsNullOrWhiteSpace(permission.Label) ? permission.DeveloperName : permission.Label;
            UpsertSetupRecord(new CustomPermission
            {
                Id = ID.valueOf("0CP" + index.ToString("000000000000")),
                DeveloperName = permission.DeveloperName,
                MasterLabel = label,
                Label = label,
                Description = permission.Description,
                NamespacePrefix = null
            });
            index++;
        }

        customPermissionsLoaded = true;
    }

    private static DiscoveredCustomPermission ParseCustomPermission(string file)
    {
        var fileName = Path.GetFileName(file) ?? string.Empty;
        const string suffix = ".customPermission-meta.xml";
        if (!fileName.EndsWith(suffix, StringComparison.OrdinalIgnoreCase) || fileName.Length <= suffix.Length)
        {
            return null;
        }

        var developerName = fileName.Substring(0, fileName.Length - suffix.Length);
        var meta = File.Exists(file) ? File.ReadAllText(file) : string.Empty;
        return new DiscoveredCustomPermission
        {
            DeveloperName = developerName,
            Label = XmlValue(meta, "label") ?? developerName,
            Description = XmlValue(meta, "description")
        };
    }

    private sealed class DiscoveredCustomPermission
    {
        public string DeveloperName { get; set; }
        public string Label { get; set; }
        public string Description { get; set; }
    }

    private static void SeedApexClasses()
    {
        if (apexClassesLoaded)
        {
            return;
        }

        var names = new System.Collections.Generic.SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            System.Type[] types;
            try
            {
                types = assembly.GetTypes();
            }
            catch (ReflectionTypeLoadException ex)
            {
                types = ex.Types.Where(type => type != null).ToArray();
            }
            catch
            {
                continue;
            }

            foreach (var type in types)
            {
                if (type == null || !type.IsClass || type.IsNested || type.ContainsGenericParameters)
                {
                    continue;
                }

                if (type.Namespace is not ("UserApex" or "Moxygen"))
                {
                    continue;
                }

                if (type.Name.StartsWith("Moxygen", StringComparison.Ordinal) ||
                    TriggerDispatcher.IsRegisteredTrigger(type.Name))
                {
                    continue;
                }

                names.Add(type.Name);
            }
        }

        if (ApexClassSources.Bodies.Count > 0) names.RemoveWhere(n => !ApexClassSources.Bodies.ContainsKey(n));
        names.UnionWith(ApexClassSources.Bodies.Keys);
        var index = 1;
        foreach (var name in names)
        {
            var id = ID.valueOf("01p" + index.ToString("000000000000"));
            ApexClassIds[name] = id;
            ApexClassSources.Bodies.TryGetValue(name, out var body);
            var apexClass = new ApexClass
            {
                Id = id,
                Body = body,
                Name = name,
                NamespacePrefix = null,
                Status = "Active",
                IsValid = true,
                ApiVersion = RecipesCompat.ApiVersions.TryGetValue(name, out var version) ? version : 61.0m,
                LengthWithoutComments = string.IsNullOrEmpty(body) ? 1 : body.Length
            };
            StampAudit(apexClass);
            UpsertSetupRecord(apexClass);
            index++;
        }

        apexClassesLoaded = true;
    }

    private static void SeedApexTriggers()
    {
        if (apexTriggersLoaded)
        {
            return;
        }

        var bodies = LoadTriggerBodies();
        var index = 1;
        foreach (var registration in TriggerDispatcher.RegisteredTriggers
                     .OrderBy(item => item.Name, StringComparer.OrdinalIgnoreCase))
        {
            bodies.TryGetValue(registration.Name, out var body);
            var apexTrigger = new ApexTrigger
            {
                Id = ID.valueOf("01q" + index.ToString("000000000000")),
                Name = registration.Name,
                NamespacePrefix = null,
                TableEnumOrId = registration.SObjectName,
                Status = "Active",
                IsValid = true,
                ApiVersion = 61.0m,
                Body = body,
                LengthWithoutComments = string.IsNullOrEmpty(body) ? 1 : body.Length
            };
            StampAudit(apexTrigger);
            UpsertSetupRecord(apexTrigger);
            index++;
        }

        apexTriggersLoaded = true;
    }

    private static void SeedApexPages()
    {
        if (apexPagesLoaded)
        {
            return;
        }

        var pages = DiscoverVisualforcePages();
        var index = 1;
        foreach (var page in pages.OrderBy(item => item.Name, StringComparer.OrdinalIgnoreCase))
        {
            var apexPage = new ApexPage
            {
                Id = ID.valueOf("066" + index.ToString("000000000000")),
                Name = page.Name,
                MasterLabel = page.MasterLabel,
                NamespacePrefix = null,
                ControllerType = page.ControllerType,
                ControllerKey = page.ControllerKey,
                ApiVersion = page.ApiVersion,
                Markup = page.Markup
            };
            UpsertSetupRecord(apexPage);
            index++;
        }

        apexPagesLoaded = true;
    }

    private static System.Collections.Generic.Dictionary<string, string> LoadTriggerBodies()
    {
        var bodies = new System.Collections.Generic.Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var pair in ApexClassSources.Triggers) bodies[pair.Key] = pair.Value;
        foreach (var file in FindApexFiles("*.trigger"))
        {
            bodies[Path.GetFileNameWithoutExtension(file)] = File.ReadAllText(file);
        }

        return bodies;
    }

    private static System.Collections.Generic.List<DiscoveredPage> DiscoverVisualforcePages()
    {
        var pages = new System.Collections.Generic.Dictionary<string, DiscoveredPage>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in FindApexFiles("*.page"))
        {
            var name = Path.GetFileNameWithoutExtension(file);
            var markup = File.ReadAllText(file);
            var metaPath = file + "-meta.xml";
            var meta = File.Exists(metaPath) ? File.ReadAllText(metaPath) : string.Empty;
            pages[name] = ParseVisualforcePage(name, markup, meta);
        }

        foreach (var name in Page.RegisteredNames())
        {
            if (!string.IsNullOrWhiteSpace(name) && !pages.ContainsKey(name))
            {
                pages[name] = new DiscoveredPage
                {
                    Name = name,
                    MasterLabel = name,
                    ControllerType = "Not Specified",
                    ApiVersion = 61.0m
                };
            }
        }

        return pages.Values.ToList();
    }

    private static DiscoveredPage ParseVisualforcePage(string name, string markup, string meta)
    {
        var page = new DiscoveredPage
        {
            Name = name,
            MasterLabel = XmlValue(meta, "label") ?? name,
            Markup = markup,
            ApiVersion = ParseApiVersion(XmlValue(meta, "apiVersion")) ?? 61.0m,
            ControllerType = "Not Specified"
        };

        var header = System.Text.RegularExpressions.Regex.Match(markup ?? string.Empty, @"<apex:page\b([^>]*)>", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        var attributes = header.Success ? header.Groups[1].Value : string.Empty;
        var standardController = AttributeValue(attributes, "standardController");
        var customController = AttributeValue(attributes, "controller");
        var recordSetVar = AttributeValue(attributes, "recordSetVar");
        if (!string.IsNullOrWhiteSpace(standardController) && !string.IsNullOrWhiteSpace(recordSetVar))
        {
            page.ControllerType = "StandardSet";
            page.ControllerKey = standardController;
        }
        else if (!string.IsNullOrWhiteSpace(standardController))
        {
            page.ControllerType = "Standard";
            page.ControllerKey = standardController;
        }
        else if (!string.IsNullOrWhiteSpace(customController))
        {
            page.ControllerType = "Custom";
            page.ControllerKey = customController;
        }

        return page;
    }

    private static string AttributeValue(string attributes, string name)
    {
        var match = System.Text.RegularExpressions.Regex.Match(attributes ?? string.Empty, @"(?<![A-Za-z])" + name + @"\s*=\s*[""']([^""']+)[""']", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        return match.Success ? match.Groups[1].Value : null;
    }

    private static string XmlValue(string xml, string name)
    {
        if (string.IsNullOrWhiteSpace(xml))
        {
            return null;
        }

        var match = System.Text.RegularExpressions.Regex.Match(xml, "<" + name + @">([^<]*)</" + name + ">", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        return match.Success ? match.Groups[1].Value.Trim() : null;
    }

    private static decimal? ParseApiVersion(string value) =>
        decimal.TryParse(value, out var version) ? version : null;

    private static System.Collections.Generic.List<string> FindApexFiles(string pattern)
    {
        var files = new System.Collections.Generic.SortedSet<string>(StringComparer.OrdinalIgnoreCase);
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
                CollectApexFiles(Path.Combine(current.FullName, "apex"), pattern, files);
                current = current.Parent;
            }
        }

        return files.ToList();
    }

    private static void CollectApexFiles(string directory, string pattern, System.Collections.Generic.SortedSet<string> files)
    {
        if (string.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory))
        {
            return;
        }

        try
        {
            foreach (var file in Directory.GetFiles(directory, pattern, SearchOption.AllDirectories))
            {
                files.Add(file);
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    private sealed class DiscoveredPage
    {
        public string Name { get; set; }
        public string MasterLabel { get; set; }
        public string ControllerType { get; set; }
        public string ControllerKey { get; set; }
        public decimal? ApiVersion { get; set; }
        public string Markup { get; set; }
    }

    private static void SyncAsyncJobs()
    {
        SeedApexClasses();
        foreach (var job in AsyncRuntime.TrackedJobs)
        {
            var record = new AsyncApexJob
            {
                Id = job.Id,
                Status = job.Status,
                JobType = job.JobType,
                ApexClassId = job.ClassName != null && ApexClassIds.TryGetValue(job.ClassName, out var classId) ? classId : null,
                CronTriggerId = job.CronTriggerId,
                MethodName = job.MethodName,
                ExtendedStatus = job.ExtendedStatus,
                JobItemsProcessed = job.JobItemsProcessed,
                TotalJobItems = job.TotalJobItems,
                NumberOfErrors = job.NumberOfErrors,
                CompletedDate = job.CompletedDate
            };
            record.put("CreatedDate", job.CreatedDate);
            record.put("CreatedById", SecurityRuntime.DefaultUserId);
            UpsertSetupRecord(record);
            if (job.WorkerId == null) continue;
            var worker = new AsyncApexJob
            {
                Id = job.WorkerId, Status = job.Status == "Processing" ? "Queued" : job.Status, JobType = "BatchApexWorker", ApexClassId = record.ApexClassId,
                ExtendedStatus = job.ExtendedStatus, JobItemsProcessed = job.JobItemsProcessed, TotalJobItems = job.TotalJobItems,
                NumberOfErrors = job.NumberOfErrors, CompletedDate = job.CompletedDate
            };
            worker.put("ParentJobId", job.Id);
            worker.put("LastProcessed", job.LastProcessed);
            worker.put("LastProcessedOffset", job.LastProcessedOffset);
            worker.put("CreatedDate", job.CreatedDate);
            worker.put("CreatedById", SecurityRuntime.DefaultUserId);
            UpsertSetupRecord(worker);
        }
    }

    private static void SyncCronTriggers()
    {
        foreach (var trigger in AsyncRuntime.TrackedCronTriggers)
        {
            if (trigger.Aborted)
            {
                DataStore.getAllBySot(SchemaCatalog.TypeFromId(trigger.Id))?.remove(trigger.Id);
                DataStore.getAllBySot(SchemaCatalog.TypeFromId(trigger.CronJobDetailId))?.remove(trigger.CronJobDetailId);
                continue;
            }

            var detail = new CronJobDetail
            {
                Id = trigger.CronJobDetailId,
                Name = trigger.JobName,
                JobType = "7"
            };
            UpsertSetupRecord(detail);

            var record = new CronTrigger
            {
                Id = trigger.Id,
                CronJobDetailId = trigger.CronJobDetailId,
                State = trigger.State,
                NextFireTime = trigger.NextFireTime,
                PreviousFireTime = trigger.PreviousFireTime,
                StartTime = trigger.StartTime,
                CreatedDate = trigger.StartTime,
                CronExpression = trigger.CronExpression,
                TimeZoneSidKey = trigger.TimeZone ?? DefaultTimeZone.Id,
                TimesTriggered = trigger.TimesTriggered,
                OwnerId = trigger.OwnerId ?? UserInfo.getUserId()
            };
            record.put("CreatedById", record.OwnerId);
            UpsertSetupRecord(record);
        }
    }

    private static void SeedUserLicense()
    {
        if (userLicenseLoaded)
        {
            return;
        }

        var license = new UserLicense
        {
            Id = ID.valueOf("100000000000001"),
            Name = "Salesforce",
            LicenseDefinitionKey = "SFDC",
            Status = "Active",
            TotalLicenses = 10,
            UsedLicenses = 1
        };
        license.put("MasterLabel", "Salesforce");
        UpsertSetupRecord(license);
        userLicenseLoaded = true;
    }

    private static void SeedBusinessHours()
    {
        if (businessHoursLoaded)
        {
            return;
        }

        var midnight = Time.newInstance(0, 0, 0, 0);
        UpsertSetupRecord(new BusinessHours
        {
            Id = ID.valueOf("01m000000000001"),
            Name = "Default",
            IsDefault = true,
            IsActive = true,
            TimeZoneSidKey = "America/Los_Angeles",
            SundayStartTime = midnight,
            SundayEndTime = midnight,
            MondayStartTime = midnight,
            MondayEndTime = midnight,
            TuesdayStartTime = midnight,
            TuesdayEndTime = midnight,
            WednesdayStartTime = midnight,
            WednesdayEndTime = midnight,
            ThursdayStartTime = midnight,
            ThursdayEndTime = midnight,
            FridayStartTime = midnight,
            FridayEndTime = midnight,
            SaturdayStartTime = midnight,
            SaturdayEndTime = midnight
        });
        businessHoursLoaded = true;
    }

    private static bool IsRecordTypeQuery(string query) =>
        System.Text.RegularExpressions.Regex.IsMatch(
            query,
            @"(?<![A-Za-z0-9_])RecordType(?![A-Za-z0-9_])",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    private static void SeedRecordTypes()
    {
        if (recordTypesLoaded)
        {
            return;
        }

        foreach (var info in RecordTypeCatalog.AllQueryRows().Where(RecordTypeCatalog.Queryable))
        {
            UpsertSetupRecord(RecordTypeCatalog.ToRecord(info));
        }

        recordTypesLoaded = true;
    }

    private static void StampAudit(SObject record)
    {
        var created = Datetime.newInstance(1577836800000L);
        record.put("CreatedById", SecurityRuntime.DefaultUserId);
        record.put("LastModifiedById", SecurityRuntime.DefaultUserId);
        record.put("CreatedDate", created);
        record.put("LastModifiedDate", created);
        record.put("SystemModstamp", created);
    }

    private static void UpsertSetupRecord(SObject record)
    {
        DataStore.put(record);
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
        var created = Datetime.newInstance(1577836800000L);
        organization.put("CreatedById", SecurityRuntime.DefaultUserId);
        organization.put("LastModifiedById", SecurityRuntime.DefaultUserId);
        organization.put("CreatedDate", created);
        organization.put("LastModifiedDate", created);
        organization.put("SystemModstamp", created);
        organization.put("IsSandbox", false);
        organization.put("InstanceName", "NA1");
        organization.put("OrganizationType", "Developer Edition");
        organization.put("LanguageLocaleKey", "en_US");
        organization.put("TimeZoneSidKey", DefaultTimeZone.Id);
        organization.put("DefaultLocaleSidKey", "en_US");
        SharingRuntime.FillOrganization(organization);
        UpsertSetupRecord(organization);
        organizationLoaded = true;
    }

    private static void LoadProfile()
    {
        if (profileLoaded)
        {
            return;
        }

        var profile = new Profile();
        profile.Id = ID.valueOf("00e000000000001");
        profile.Name = "System Administrator";
        profile.DeveloperName = "System_Administrator";
        profile.put("UserType", "Standard");
        UpsertSetupRecord(profile);
        profileLoaded = true;
    }

    private static bool IsCurrentUserQuery(string query) =>
        System.Text.RegularExpressions.Regex.IsMatch(
            query,
            @"(?<![A-Za-z0-9_])User(?![A-Za-z0-9_])",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    private static void LoadUserRole()
    {
        if (userRoleLoaded)
        {
            AssignCurrentUserRole();
            return;
        }

        var role = new UserRole();
        role.Id = SecurityRuntime.DefaultRoleId;
        role.Name = "CEO";
        role.DeveloperName = "CEO";
        UpsertSetupRecord(role);
        userRoleLoaded = true;
        AssignCurrentUserRole();
    }

    private static void TruncateNames(Apex.System.List<SObject> records)
    {
        if (records == null) return;
        foreach (var record in records)
        {
            if (record?.ApiName == null || !record.ApiName.EndsWith("__c", StringComparison.OrdinalIgnoreCase)) continue;
            if (record.getOptions()?.AllowFieldTruncation == true && record.get("Name") is string { Length: > 80 } name) record.put("Name", name.Substring(0, 80));
        }
    }

    // A custom object saved without a Name takes its Id as the Name.
    private static Apex.System.List<T> DefaultNames<T>(Apex.System.List<T> results) where T : Database.SaveResult
    {
        if (results == null) return results;
        foreach (var result in results)
        {
            if (result == null || !result.isSuccess() || result.getId() is not { } id) continue;
            var type = SchemaCatalog.TypeFromId(id);
            var name = type?.ToString();
            if (name == null || !name.EndsWith("__c", StringComparison.OrdinalIgnoreCase) || !string.IsNullOrWhiteSpace(SchemaCatalog.GetCustomSettingsType(name))) continue;
            var stored = DataStore.getAllBySot(type)?.get(id);
            if (stored == null || !string.IsNullOrEmpty(Convert.ToString(stored.get("Name")))) continue;
            var field = type.getDescribe().fields.getMap().get("Name")?.getDescribe();
            if (field == null || field.isAutoNumber()) continue;
            stored.put("Name", id.to15());
        }
        return results;
    }

    private static void LoadUserForDml(Apex.System.List<SObject> records)
    {
        if (userLoaded || records == null) return;
        foreach (var record in records)
        {
            if (record?.Id != null && record.Id == SecurityRuntime.DefaultUserId) { LoadCurrentUser(); return; }
        }
    }

    private static void LoadCurrentUser()
    {
        LoadUserRole();
        if (userLoaded)
        {
            AssignCurrentUserRole();
            return;
        }

        var existing = FindStoredRecord(User.SObjectType, SecurityRuntime.DefaultUserId);
        if (existing == null)
        {
            var user = new User();
            user.Id = SecurityRuntime.DefaultUserId;
            user.FirstName = "Local";
            user.LastName = "User";
            user.Name = "Local User";
            user.Username = "local@moxygen.sharp";
            user.Email = "local@moxygen.sharp";
            user.Alias = "local";
            user.IsActive = true;
            user.ProfileId = SecurityRuntime.AdminProfileId;
            user.UserRoleId = SecurityRuntime.DefaultRoleId;
            user.TimeZoneSidKey = DefaultTimeZone.Id;
            user.LocaleSidKey = "en_US";
            user.LanguageLocaleKey = "en_US";
            user.EmailEncodingKey = "UTF-8";
            Wide8BCompat.StampSetup(user);
            Wide19MCompat.SeedUser(user);
            UpsertSetupRecord(user);
        }
        else
        {
            existing.put("UserRoleId", SecurityRuntime.DefaultRoleId);
            if (existing.get("ProfileId") == null)
            {
                existing.put("ProfileId", SecurityRuntime.AdminProfileId);
            }
        }

        userLoaded = true;
    }

    private static void AssignCurrentUserRole()
    {
        var user = FindStoredRecord(User.SObjectType, SecurityRuntime.DefaultUserId);
        user?.put("UserRoleId", SecurityRuntime.DefaultRoleId);
    }

    private static SObject FindStoredRecord(SObjectType sot, ID id)
    {
        if (sot == null || id == null)
        {
            return null;
        }

        var records = DataStore.getAllBySot(sot);
        return records != null && records.containsKey(id) ? records.get(id) : null;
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
        // The engine compares datetime binds in ISO form.
        if (value is Datetime stamp) return stamp.toDateTime().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", System.Globalization.CultureInfo.InvariantCulture);
        SecurityRuntime.PrepareAutomatedProcessBind(value);
        // SOQL treats an empty string as null.
        if (value is string { Length: 0 }) return null;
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
        if (directory == null && RecipesCompat.Resources.Count == 0)
        {
            return;
        }

        var index = 1;
        var loaded = new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in (directory == null ? Array.Empty<string>() : Directory.GetFiles(directory, "*.json")).OrderBy(path => path, StringComparer.Ordinal))
        {
            loaded.Add(Path.GetFileNameWithoutExtension(file));
            var resource = new StaticResource();
            resource.Name = Path.GetFileNameWithoutExtension(file);
            resource.Body = Blob.valueOf(File.ReadAllText(file));
            resource.Id = ID.valueOf("081" + index.ToString("000000000000"));
            MockDatabase.doMockInsert(resource);
            index++;
        }

        foreach (var pair in RecipesCompat.Resources.OrderBy(p => p.Key, StringComparer.OrdinalIgnoreCase))
        {
            if (!loaded.Add(pair.Key)) continue;
            var resource = new StaticResource { Name = pair.Key, Body = new Blob(pair.Value), Id = ID.valueOf("081" + index.ToString("000000000000")) };
            resource.SystemModstamp = Datetime.newInstanceGmt(2020, 1, 1);
            if (RecipesCompat.ResourceMeta.TryGetValue(pair.Key, out var meta))
            {
                if (!string.IsNullOrEmpty(meta.ContentType)) resource.ContentType = meta.ContentType;
                if (!string.IsNullOrEmpty(meta.CacheControl)) resource.CacheControl = meta.CacheControl;
                resource.BodyLength = pair.Value.Length;
            }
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

internal static class DataCompatBridge
{
    public static void Install(Action<string> prepare)
    {
        DataCompatRuntime.Reset();
        DataCompatRuntime.StoreHandler = () => DataStore.mockRecords
            .Where(t => t.Value != null)
            .Select(t => new System.Collections.Generic.KeyValuePair<string, System.Collections.Generic.IEnumerable<SObject>>(t.Key.ToString(), t.Value.Values.ToArray()))
            .ToArray();
        DataCompatRuntime.SetDeletedHandler = (record, deleted) =>
        {
            if (deleted) DataStore.softDelete(record.Id);
            else DataStore.restore(record.Id);
            record.put("IsDeleted", deleted);
        };

        var query = LocalDatabase.QueryHandler;
        var count = LocalDatabase.CountHandler;
        var aggregate = LocalDatabase.AggregateHandler;
        SoqlCompat.Fetch = query;
        SoqlCompat.Seed = prepare;
        SoqlCompat.DateFunction = DateFuncs.execute;
        LocalDatabase.QueryHandler = (q, b) => Run(q, prepare, s => { s = SoqlCompat.Prepare(s, ref b); return SoqlDistance.Run(s, b, (x, y) => SoqlFormat.Run(x, y, query)); });
        LocalDatabase.CountHandler = (q, b) => Run(q, prepare, s => { s = SoqlCompat.Prepare(s, ref b); return count(s, b); });
        LocalDatabase.AggregateHandler = (q, b) => Run(q, prepare, s => { s = SoqlCompat.Prepare(s, ref b); return SoqlAggregate.Run(s, b) ?? DataCompatRuntime.FillEmptyAggregate(s, aggregate(s, b)); });
    }

    private static T Run<T>(string soql, Action<string> prepare, Func<string, T> handler)
    {
        soql = SoqlWide3.Space(DataCompatRuntime.StripAllRows(soql, out var allRows));
        if (soql != null && (soql.Contains("CreatedBy.", StringComparison.OrdinalIgnoreCase) || soql.Contains("LastModifiedBy.", StringComparison.OrdinalIgnoreCase) || soql.Contains("Owner.", StringComparison.OrdinalIgnoreCase)))
        {
            prepare("User");
        }

        var previous = DataCompatRuntime.IncludeDeleted;
        var previousUser = DataCompatRuntime.UserQuery;
        DataCompatRuntime.IncludeDeleted = allRows;
        DataCompatRuntime.UserQuery = true;
        try { return handler(soql); }
        finally
        {
            DataCompatRuntime.IncludeDeleted = previous;
            DataCompatRuntime.UserQuery = previousUser;
        }
    }
}
