using System.Globalization;
using System.Xml.Linq;
using Apex.SObjects;

namespace Apex.System;

// Runs approval processes defined in metadata. All instance state lives in
// the in-memory database, so resets and savepoints cover it.
public static partial class ApprovalRuntime
{
    private const string StepKey = "MoxygenApprovalStep";

    private static readonly global::System.Collections.Generic.List<Definition> Definitions = new();
    private static readonly Dictionary<string, FieldUpdate> FieldUpdates = new(StringComparer.OrdinalIgnoreCase);
    private static int sequence;

    public static void RegisterProcess(string fullName, string xml)
    {
        var root = XElement.Parse(xml);
        fullName = Read(root, "fullName") ?? fullName;
        var dot = fullName.IndexOf('.');
        if (dot <= 0)
        {
            return;
        }

        var definition = new Definition
        {
            ObjectName = fullName.Substring(0, dot),
            Name = fullName.Substring(dot + 1),
            Label = Read(root, "label"),
            Description = Read(root, "description"),
            Active = Flag(root, "active"),
            Order = int.TryParse(Read(root, "processOrder"), out var order) ? order : int.MaxValue,
            FinalApprovalLock = Flag(root, "finalApprovalRecordLock"),
            FinalRejectionLock = Flag(root, "finalRejectionRecordLock"),
            InitialActions = Actions(root, "initialSubmissionActions"),
            FinalApprovalActions = Actions(root, "finalApprovalActions"),
            FinalRejectionActions = Actions(root, "finalRejectionActions"),
            RecallActions = Actions(root, "recallActions"),
            HierarchyField = Read(Child(root, "nextAutomatedApprover"), "userHierarchyField"),
            HierarchyOfOwner = Flag(Child(root, "nextAutomatedApprover"), "useApproverFieldOfRecordOwner"),
            Submitters = Children(root, "allowedSubmitters").Select(e => (Read(e, "type"), Read(e, "submitter"))).ToList()
        };
        definition.Criteria = ParseCriteria(definition.ObjectName, definition.Name, Child(root, "entryCriteria"));
        foreach (var element in Children(root, "approvalStep"))
        {
            var assigned = Child(element, "assignedApprover");
            var step = new Step
            {
                Name = Read(element, "name"),
                Label = Read(element, "label"),
                Description = Read(element, "description"),
                IfCriteriaNotMet = Read(element, "ifCriteriaNotMet") ?? "ApproveRecord",
                RejectBehavior = Read(Child(element, "rejectBehavior"), "type") ?? "RejectRequest",
                Unanimous = Is(Read(assigned, "whenMultipleApprovers"), "Unanimous"),
                Approvers = Children(assigned, "approver").Select(e => (Read(e, "type"), Read(e, "name"))).ToList(),
                ApprovalActions = Actions(element, "approvalActions"),
                RejectionActions = Actions(element, "rejectionActions")
            };
            step.Criteria = ParseCriteria(definition.ObjectName, definition.Name + "." + step.Name, Child(element, "entryCriteria"));
            definition.Steps.Add(step);
        }

        Definitions.RemoveAll(d => Is(d.ObjectName, definition.ObjectName) && Is(d.Name, definition.Name));
        Definitions.Add(definition);
        Definitions.Sort((a, b) =>
        {
            var byObject = string.Compare(a.ObjectName, b.ObjectName, StringComparison.OrdinalIgnoreCase);
            if (byObject != 0) return byObject;
            return a.Order != b.Order ? a.Order.CompareTo(b.Order) : string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
        });

        var node = 0;
        for (var i = 0; i < Definitions.Count; i++)
        {
            Definitions[i].Id = MakeId("04a", i + 1);
            foreach (var step in Definitions[i].Steps)
            {
                step.Id = MakeId("04b", ++node);
            }
        }
    }

    public static void RegisterWorkflow(string objectName, string xml)
    {
        var root = XElement.Parse(xml);
        foreach (var element in Children(root, "fieldUpdates"))
        {
            var update = new FieldUpdate
            {
                Name = Read(element, "fullName"),
                Field = Read(element, "field"),
                Operation = Read(element, "operation") ?? "Literal",
                Literal = Child(element, "literalValue")?.Value,
                Formula = Read(element, "formula"),
                LookupValue = Read(element, "lookupValue"),
                LookupType = Read(element, "lookupValueType"),
                TargetObject = Read(element, "targetObject")
            };
            FieldUpdates[objectName + "." + update.Name] = update;
        }

        RegisterRules(objectName, root);
    }

    public static void Seed()
    {
        if (Definitions.Count == 0 || LocalDatabase.StoreHandler == null)
        {
            return;
        }

        if (All("ProcessDefinition").Any())
        {
            return;
        }

        foreach (var definition in Definitions)
        {
            SchemaCatalog.LinkApprovalChildren(definition.ObjectName);
            Store(new ProcessDefinition
            {
                Id = definition.Id,
                Name = definition.Label ?? definition.Name,
                DeveloperName = definition.Name,
                Type = "Approval",
                Description = definition.Description,
                TableEnumOrId = definition.ObjectName,
                LockType = "Admin",
                State = definition.Active ? "Active" : "Inactive"
            });
            foreach (var step in definition.Steps)
            {
                Store(new ProcessNode
                {
                    Id = step.Id,
                    Name = step.Label ?? step.Name,
                    DeveloperName = step.Name,
                    ProcessDefinitionId = definition.Id,
                    Description = step.Description
                });
            }
        }
    }

    public static List<T> Children<T>(List<SObject> records) where T : SObject =>
        records == null ? new List<T>() : new List<T>(records.OfType<T>());

    internal static List<Approval.ProcessResult> Process(IReadOnlyList<Approval.ProcessRequest> requests, bool allOrNone)
    {
        if (requests.Any(request => request == null))
        {
            throw new NullPointerException();
        }

        Limits.recordDml(requests.Count);
        Seed();
        // Load the current user before any snapshot is taken.
        FindUser(UserInfo.getUserId());
        var batch = allOrNone ? Database.InternalSavepoint() : null;
        var results = new List<Approval.ProcessResult>();
        var exception = new DmlException();
        string first = null;
        for (var i = 0; i < requests.Count; i++)
        {
            var savepoint = Database.InternalSavepoint();
            try
            {
                results.add(requests[i] is Approval.ProcessSubmitRequest submit
                    ? Submit(submit)
                    : Act((Approval.ProcessWorkitemRequest)requests[i]));
            }
            catch (Failure failure)
            {
                Database.InternalRollback(savepoint);
                var error = failure.Error;
                if (allOrNone)
                {
                    exception.AddDmlError(i, null, error);
                    first ??= "Process failed. First exception on row " + i + "; first error: " + error.statusCode + ", " +
                        error.message + ": [" + string.Join(", ", error.getFields()) + "]";
                }

                var failed = new Approval.ProcessResult { success = false, entityId = (requests[i] as Approval.ProcessSubmitRequest)?.getObjectId() };
                failed.errors.add(error);
                results.add(failed);
            }
            catch
            {
                Database.InternalRollback(savepoint);
                if (batch != null)
                {
                    Database.InternalRollback(batch);
                }

                throw;
            }
        }

        if (first != null)
        {
            Database.InternalRollback(batch);
            exception.setMessage(first);
            throw exception;
        }

        return results;
    }

    private static Approval.ProcessResult Submit(Approval.ProcessSubmitRequest request)
    {
        var id = request.getObjectId() ?? throw Fail(StatusCode.REQUIRED_FIELD_MISSING, "missing required field");
        var record = Find(id) ?? throw Fail(StatusCode.INVALID_CROSS_REFERENCE_KEY, "invalid cross reference id");
        if (record.IsDeleted)
        {
            throw Fail(StatusCode.ENTITY_IS_DELETED, "entity is deleted");
        }

        if (All<ProcessInstance>().Any(instance => instance.TargetObjectId == id && instance.Status == "Pending"))
        {
            throw Fail(StatusCode.ALREADY_IN_PROCESS, "This record is currently in an approval process. A record can be in only one approval process at a time.");
        }

        var submitter = request.getSubmitterId() ?? UserInfo.getUserId();
        if (FindUser(submitter) == null)
        {
            throw Fail(StatusCode.INVALID_CROSS_REFERENCE_KEY, "invalid cross reference id");
        }

        var requested = request.getProcessDefinitionNameOrId();
        var named = !string.IsNullOrWhiteSpace(requested);
        var definition = Definitions.FirstOrDefault(d =>
            d.Active && Is(d.ObjectName, record.ApiName) &&
            (!named || Matches(d, requested.Trim())) &&
            CanSubmit(d, record, submitter) &&
            ((named && request.getSkipEntryCriteria()) || Evaluate(d.Criteria, record)));
        if (definition == null)
        {
            throw Fail(StatusCode.NO_APPLICABLE_PROCESS, "No applicable approval process was found.");
        }

        var run = new Run
        {
            Definition = definition,
            Request = request,
            Instance = new ProcessInstance
            {
                Id = NextId("04g"),
                ProcessDefinitionId = definition.Id,
                TargetObjectId = id,
                Status = "Pending",
                SubmittedById = submitter
            }
        };
        SetElapsed(run.Instance, null);
        Store(run.Instance);
        AddStep(run, null, "Started", submitter, submitter, request.getComments(), null);
        Approval.SetLocked(id, true);
        Execute(run, definition.InitialActions);
        Advance(run, 0, skippedFirst: false);
        return Finish(run);
    }

    private static bool Matches(Definition definition, string requested) =>
        Is(definition.Name, requested) ||
        (requested.Length is 15 or 18 && definition.Id.Equals(requested));

    private static Approval.ProcessResult Act(Approval.ProcessWorkitemRequest request)
    {
        var id = request.getWorkitemId() ?? throw Fail(StatusCode.REQUIRED_FIELD_MISSING, "missing required field");
        var action = new[] { "Approve", "Reject", "Removed" }.FirstOrDefault(a => Is(a, request.getAction()));
        if (action == null)
        {
            throw string.IsNullOrWhiteSpace(request.getAction())
                ? Fail(StatusCode.REQUIRED_FIELD_MISSING, "missing required field")
                : Fail(StatusCode.INVALID_OPERATION, "Illegal transition type");
        }

        if (Find(id) is not ProcessInstanceWorkitem workitem)
        {
            throw Fail(StatusCode.INVALID_CROSS_REFERENCE_KEY, "invalid cross reference id");
        }

        var instance = Find(workitem.ProcessInstanceId) as ProcessInstance;
        var definition = Definitions.FirstOrDefault(d => d.Id == instance?.ProcessDefinitionId)
            ?? throw Fail(StatusCode.INVALID_CROSS_REFERENCE_KEY, "invalid cross reference id");
        var run = new Run { Definition = definition, Request = request, Instance = instance };
        var index = Convert.ToInt32(workitem.get(StepKey), CultureInfo.InvariantCulture);
        var step = definition.Steps[index];
        var actor = UserInfo.getUserId();
        instance.LastActorId = actor;

        var status = action switch { "Approve" => "Approved", "Reject" => "Rejected", _ => "Removed" };
        AddStep(run, step, status, actor, workitem.OriginalActorId, request.getComments(), workitem.CreatedDate);
        RemoveWorkitem(workitem.Id);
        var remaining = Workitems(instance.Id);

        if (action == "Approve" && step.Unanimous && remaining.Count > 0)
        {
            return Finish(run);
        }

        foreach (var other in remaining)
        {
            if (action != "Removed")
            {
                AddStep(run, step, "NoResponse", other.ActorId, other.OriginalActorId, null, other.CreatedDate);
            }

            RemoveWorkitem(other.Id);
        }

        switch (action)
        {
            case "Approve":
                Execute(run, step.ApprovalActions);
                Advance(run, index + 1, skippedFirst: false);
                break;
            case "Reject":
                Execute(run, step.RejectionActions);
                var previous = Is(step.RejectBehavior, "BackToPrevious") ? PreviousStep(run, index) : -1;
                if (previous >= 0)
                {
                    Enter(run, previous, PreviousApprovers(run, previous));
                }
                else
                {
                    Complete(run, "Rejected");
                }
                break;
            default:
                Complete(run, "Removed");
                break;
        }

        return Finish(run);
    }

    private static int PreviousStep(Run run, int index)
    {
        for (var i = index - 1; i >= 0; i--)
        {
            if (PreviousApprovers(run, i).Count > 0)
            {
                return i;
            }
        }

        return -1;
    }

    private static global::System.Collections.Generic.List<ID> PreviousApprovers(Run run, int index) =>
        All<ProcessInstanceStep>()
            .Where(s => s.ProcessInstanceId == run.Instance.Id && s.StepNodeId == run.Definition.Steps[index].Id && s.StepStatus is "Approved" or "NoResponse")
            .Select(s => s.OriginalActorId).Distinct().ToList();

    private static void Advance(Run run, int start, bool skippedFirst)
    {
        var steps = run.Definition.Steps;
        for (var i = start; i < steps.Count; i++)
        {
            var step = steps[i];
            if (Evaluate(step.Criteria, Find(run.Instance.TargetObjectId)))
            {
                Enter(run, i, null);
                return;
            }

            // When the first step was skipped and a later step also does not
            // apply, Salesforce rejects the request.
            if (skippedFirst || Is(step.IfCriteriaNotMet, "RejectRecord"))
            {
                Complete(run, "Rejected");
                return;
            }

            if (!Is(step.IfCriteriaNotMet, "GotoNextStep"))
            {
                break;
            }

            skippedFirst = i == 0;
        }

        Complete(run, "Approved");
    }

    private static void Enter(Run run, int index, global::System.Collections.Generic.List<ID> approvers)
    {
        var step = run.Definition.Steps[index];
        approvers ??= ResolveApprovers(run, index);
        foreach (var approver in approvers.Distinct())
        {
            var workitem = new ProcessInstanceWorkitem
            {
                Id = NextId("04i"),
                ProcessInstanceId = run.Instance.Id,
                ActorId = approver,
                OriginalActorId = approver
            };
            workitem.put(StepKey, index);
            SetElapsed(workitem, null);
            Store(workitem);
            StoreHistory(run, workitem.Id, step, "Pending", true, approver, approver, null, workitem);
            run.Created.Add(workitem.Id);
        }
    }

    private static global::System.Collections.Generic.List<ID> ResolveApprovers(Run run, int index)
    {
        var step = run.Definition.Steps[index];
        var record = Find(run.Instance.TargetObjectId);
        var approvers = new List<ID>();
        var configured = step.Approvers.Count > 0 ? step.Approvers : new global::System.Collections.Generic.List<(string, string)> { ("adhoc", null) };
        foreach (var (type, name) in configured)
        {
            switch ((type ?? "adhoc").ToLowerInvariant())
            {
                case "adhoc":
                    var next = run.Request.getNextApproverIds()?.Where(id => id != null).ToList();
                    if (next == null || next.Count == 0)
                    {
                        throw Fail(StatusCode.REQUIRED_FIELD_MISSING, "missing required field");
                    }

                    foreach (var id in next)
                    {
                        if (FindUser(id) == null && Find(id)?.ApiName != "Group")
                        {
                            throw Fail(StatusCode.INVALID_CROSS_REFERENCE_KEY, "invalid cross reference id");
                        }

                        approvers.Add(id);
                    }
                    break;
                case "user":
                    approvers.Add(UserByName(name)?.Id ?? throw Fail(StatusCode.INVALID_CROSS_REFERENCE_KEY, "invalid cross reference id"));
                    break;
                case "queue":
                    approvers.Add(GroupByName(name)?.Id ?? throw Fail(StatusCode.INVALID_CROSS_REFERENCE_KEY, "invalid cross reference id"));
                    break;
                case "relateduserfield":
                    var field = StripObject(name);
                    if (Is(field, "Owner")) field = "OwnerId";
                    if (Is(field, "CreatedBy")) field = "CreatedById";
                    approvers.Add(AsId(record.get(field)) ?? throw Fail(StatusCode.MANAGER_NOT_DEFINED, "Manager undefined."));
                    break;
                case "userhierarchyfield":
                    var hierarchy = run.Definition.HierarchyField ?? name ?? "Manager";
                    if (!hierarchy.EndsWith("__c", StringComparison.OrdinalIgnoreCase) && !hierarchy.EndsWith("Id", StringComparison.OrdinalIgnoreCase))
                    {
                        hierarchy += "Id";
                    }

                    var from = run.Definition.HierarchyOfOwner ? record.OwnerId ?? UserInfo.getUserId() : run.Instance.SubmittedById;
                    var earlier = run.Definition.Steps.Take(index).LastOrDefault(s => s.Approvers.Any(a => Is(a.Type, "userHierarchyField")));
                    if (earlier != null)
                    {
                        from = PreviousApprovers(run, run.Definition.Steps.IndexOf(earlier)).FirstOrDefault() ?? from;
                    }

                    approvers.Add(AsId(FindUser(from)?.get(hierarchy)) ?? throw Fail(StatusCode.MANAGER_NOT_DEFINED, "Manager undefined."));
                    break;
                default:
                    throw Fail(StatusCode.INVALID_CROSS_REFERENCE_KEY, "invalid cross reference id");
            }
        }

        return approvers;
    }

    private static bool CanSubmit(Definition definition, SObject record, ID submitter)
    {
        if (definition.Submitters.Count == 0)
        {
            return true;
        }

        var user = FindUser(submitter);
        foreach (var (type, name) in definition.Submitters)
        {
            switch ((type ?? string.Empty).ToLowerInvariant())
            {
                case "allinternalusers":
                    return true;
                case "owner":
                    if ((record.OwnerId ?? UserInfo.getUserId()) == submitter) return true;
                    break;
                case "creator":
                    if ((AsId(record.get("CreatedById")) ?? UserInfo.getUserId()) == submitter) return true;
                    break;
                case "user":
                    if (Is(user?.get("Username") as string, name)) return true;
                    break;
                case "role":
                case "rolesubordinates":
                case "rolesubordinatesinternal":
                    var roleId = AsId(user?.get("UserRoleId"));
                    var role = roleId == null ? null : All("UserRole").FirstOrDefault(r => r.Id == roleId);
                    var roleName = role?.get("DeveloperName") as string ?? (roleId == UserInfo.getUserRoleId() ? "CEO" : null);
                    if (Is(roleName, name)) return true;
                    break;
                case "group":
                    var group = GroupByName(name);
                    if (group != null && All("GroupMember").Any(m => AsId(m.get("GroupId")) == group.Id && AsId(m.get("UserOrGroupId")) == submitter)) return true;
                    break;
            }
        }

        return false;
    }

    private static void Complete(Run run, string status)
    {
        var definition = run.Definition;
        run.Instance.Status = status;
        run.Instance.CompletedDate = Datetime.now();
        SetElapsed(run.Instance, run.Instance.CreatedDate);
        Store(run.Instance);
        switch (status)
        {
            case "Approved":
                Execute(run, definition.FinalApprovalActions);
                Approval.SetLocked(run.Instance.TargetObjectId, definition.FinalApprovalLock);
                break;
            case "Rejected":
                Execute(run, definition.FinalRejectionActions);
                Approval.SetLocked(run.Instance.TargetObjectId, definition.FinalRejectionLock);
                break;
            default:
                Execute(run, definition.RecallActions);
                Approval.SetLocked(run.Instance.TargetObjectId, false);
                break;
        }
    }

    private static Approval.ProcessResult Finish(Run run)
    {
        Store(run.Instance);
        return new Approval.ProcessResult
        {
            success = true,
            entityId = run.Instance.TargetObjectId,
            instanceId = run.Instance.Id,
            instanceStatus = run.Instance.Status,
            actorIds = new List<ID>(Workitems(run.Instance.Id).Select(w => w.ActorId)),
            newWorkitemIds = run.Created
        };
    }

    private static void AddStep(Run run, Step step, string status, ID actor, ID original, string comments, Datetime since)
    {
        var row = new ProcessInstanceStep
        {
            Id = NextId("04h"),
            ProcessInstanceId = run.Instance.Id,
            StepStatus = status,
            StepNodeId = step?.Id,
            ActorId = actor,
            OriginalActorId = original,
            Comments = comments
        };
        SetElapsed(row, since);
        Store(row);
        StoreHistory(run, row.Id, step, status, false, actor, original, comments, row);
    }

    // Moxygen looks records up by id prefix, so history rows get their own
    // ids derived from the step or workitem they mirror.
    private static ID HistoryId(ID source) => ID.valueOf("0PH" + (source.ToString()[2] == 'h' ? "1" : "2") + source.ToString().Substring(4, 11));

    private static void StoreHistory(Run run, ID id, Step step, string status, bool pending, ID actor, ID original, string comments, SObject source)
    {
        Store(new ProcessInstanceHistory
        {
            Id = HistoryId(id),
            IsPending = pending,
            ProcessInstanceId = run.Instance.Id,
            TargetObjectId = run.Instance.TargetObjectId,
            StepStatus = status,
            ProcessNodeId = step?.Id,
            ActorId = actor,
            OriginalActorId = original,
            Comments = comments,
            RemindersSent = 0,
            ElapsedTimeInDays = (decimal?)source.get("ElapsedTimeInDays"),
            ElapsedTimeInHours = (decimal?)source.get("ElapsedTimeInHours"),
            ElapsedTimeInMinutes = (decimal?)source.get("ElapsedTimeInMinutes")
        });
    }

    private static void SetElapsed(SObject row, Datetime since)
    {
        var minutes = since == null ? 0m : global::System.Math.Max(0, Datetime.now().getTime() - since.getTime()) / 60000m;
        row.put("ElapsedTimeInMinutes", minutes);
        row.put("ElapsedTimeInHours", minutes / 60m);
        row.put("ElapsedTimeInDays", minutes / 1440m);
    }

    private static void Execute(Run run, global::System.Collections.Generic.List<string> actions)
    {
        if (actions.Count == 0)
        {
            return;
        }

        var record = Find(run.Instance.TargetObjectId);
        var patches = new Dictionary<ID, SObject>();
        foreach (var action in actions)
        {
            if (!FieldUpdates.TryGetValue(run.Definition.ObjectName + "." + action, out var update) || update.Field == null)
            {
                continue;
            }

            var target = record;
            if (!string.IsNullOrEmpty(update.TargetObject))
            {
                var lookup = Is(update.TargetObject, "Account") && record.get("AccountId") != null ? "AccountId" : update.TargetObject;
                var parent = AsId(record.get(lookup)) ?? AsId(record.get(lookup + "Id"));
                target = parent == null ? null : Find(parent);
                if (target == null)
                {
                    continue;
                }
            }

            var field = StripObject(update.Field);
            var fields = target.getSObjectType().getDescribe().fields.getMap();
            var describe = (fields.get(field) ?? fields.get(field + "Id"))?.getDescribe();
            if (describe == null)
            {
                continue;
            }

            if (!patches.TryGetValue(target.Id, out var patch))
            {
                patch = SchemaCatalog.NewSObject(target.ApiName);
                patch.Id = target.Id;
                patches[target.Id] = patch;
            }

            var current = patch.isSet(describe.getName()) ? patch.get(describe.getName()) : target.get(describe.getName());
            if (TryValue(update, record, describe, current, out var value))
            {
                patch.put(describe.getName(), value);
            }
        }

        foreach (var patch in patches.Values)
        {
            if (patch.getPopulatedFieldsAsMap().size() <= 1)
            {
                continue;
            }

            try
            {
                var result = Database.UpdateWithoutLimits(new List<SObject> { patch }, false)[0];
                if (!result.isSuccess())
                {
                    throw new Failure(result.getErrors().FirstOrDefault() ?? new Database.Error { statusCode = "UNKNOWN_EXCEPTION", message = "Field update failed" });
                }
            }
            catch (DmlException error)
            {
                throw Fail(error.getDmlType(0) ?? StatusCode.FIELD_CUSTOM_VALIDATION_EXCEPTION, error.getDmlMessage(0));
            }
        }
    }

    private static bool TryValue(FieldUpdate update, SObject record, DescribeFieldResult describe, object current, out object value)
    {
        value = null;
        switch (update.Operation.ToLowerInvariant())
        {
            case "null":
                return true;
            case "literal":
                value = ConvertLiteral(update.Literal, describe.getType());
                return true;
            case "formula":
                update.Compiled ??= FormulaRuntime.CompileFieldUpdate(record.ApiName, update.Name, update.Formula, describe);
                var evaluation = FormulaRuntime.Evaluate(record, update.Compiled);
                value = evaluation.Value;
                if (value is decimal number && describe.getType() == DisplayType.INTEGER)
                {
                    value = (int)number;
                }
                else if (value is string text && describe.getType() == DisplayType.REFERENCE)
                {
                    value = AsId(text);
                }

                return evaluation.Supported;
            case "lookupvalue":
                value = LookupValue(update, describe);
                return value != null;
            case "nextvalue":
            case "previousvalue":
                var options = describe.getPicklistValues().Select(entry => entry.getValue()).ToList();
                var at = options.FindIndex(option => Is(option, current as string));
                var to = at + (Is(update.Operation, "NextValue") ? 1 : -1);
                if (at < 0 || to < 0 || to >= options.Count)
                {
                    return false;
                }

                value = options[to];
                return true;
            default:
                return false;
        }
    }

    private static ID LookupValue(FieldUpdate update, DescribeFieldResult describe)
    {
        var name = update.LookupValue;
        if (string.IsNullOrEmpty(name))
        {
            return null;
        }

        if (Is(update.LookupType, "RecordType") || Is(describe.getName(), "RecordTypeId"))
        {
            var developerName = StripObject(name);
            return RecordTypeCatalog.InfosFor(describe.getSObjectType().ToString())
                .FirstOrDefault(info => Is(info.DeveloperName, developerName) || Is(info.Label, developerName))?.Id;
        }

        if (Is(update.LookupType, "Queue"))
        {
            return GroupByName(name)?.Id;
        }

        return UserByName(name)?.Id ?? AsId(name);
    }

    private static object ConvertLiteral(string literal, DisplayType type)
    {
        if (type == DisplayType.BOOLEAN)
        {
            return literal == "1" || Is(literal, "true");
        }

        if (string.IsNullOrEmpty(literal))
        {
            return null;
        }

        return type switch
        {
            DisplayType.INTEGER => int.Parse(literal, CultureInfo.InvariantCulture),
            DisplayType.DOUBLE or DisplayType.CURRENCY or DisplayType.PERCENT or DisplayType.LONG => decimal.Parse(literal, CultureInfo.InvariantCulture),
            DisplayType.DATE => Date.valueOf(literal),
            DisplayType.DATETIME => Datetime.valueOf(literal),
            DisplayType.REFERENCE => AsId(literal),
            _ => literal
        };
    }

    private static bool Evaluate(Criteria criteria, SObject record)
    {
        if (criteria == null)
        {
            return true;
        }

        if (criteria.Compiled == null)
        {
            var formula = criteria.Formula ?? FormulaRuntime.CriteriaFormula(criteria.ObjectName, criteria.Items, criteria.BooleanFilter);
            criteria.Compiled = FormulaRuntime.CompileValidation(criteria.ObjectName, "approval:" + criteria.Name, formula);
        }

        // The record already exists, so ISNEW() is false.
        return FormulaRuntime.ValidationFails(criteria.Compiled, record, record);
    }

    private static Criteria ParseCriteria(string objectName, string name, XElement element)
    {
        if (element == null)
        {
            return null;
        }

        var criteria = new Criteria
        {
            ObjectName = objectName,
            Name = name,
            Formula = Read(element, "formula"),
            BooleanFilter = Read(element, "booleanFilter"),
            Items = Children(element, "criteriaItems").Select(e => (Read(e, "field"), Read(e, "operation"), Read(e, "value"))).ToList()
        };
        return criteria.Formula == null && criteria.Items.Count == 0 ? null : criteria;
    }

    private static global::System.Collections.Generic.List<string> Actions(XElement parent, string name) =>
        Children(Child(parent, name), "action").Where(e => Is(Read(e, "type"), "FieldUpdate")).Select(e => Read(e, "name")).ToList();

    private static global::System.Collections.Generic.List<ProcessInstanceWorkitem> Workitems(ID instance) =>
        All<ProcessInstanceWorkitem>().Where(w => w.ProcessInstanceId == instance).ToList();

    private static void RemoveWorkitem(ID id)
    {
        LocalDatabase.RemoveHandler(id);
        LocalDatabase.RemoveHandler(HistoryId(id));
    }

    private static IEnumerable<SObject> All(string type) => LocalDatabase.AllHandler?.Invoke(type) ?? Enumerable.Empty<SObject>();
    private static IEnumerable<T> All<T>() where T : SObject => All(typeof(T).Name).OfType<T>();

    private static SObject Find(ID id)
    {
        try
        {
            return id == null ? null : LocalDatabase.GetById(id);
        }
        catch (global::System.Exception)
        {
            // Moxygen DataStore.getById throws when that SObject type has no rows yet.
            return null;
        }
    }

    private static SObject FindUser(ID id) => All("User").FirstOrDefault(user => user.Id == id);
    private static SObject UserByName(string name) => All("User").FirstOrDefault(user => Is(user.get("Username") as string, name));
    private static SObject GroupByName(string name) =>
        All("Group").FirstOrDefault(group => Is(group.get("DeveloperName") as string, name) || Is(group.Name, name));

    private static void Store(SObject row)
    {
        var now = Datetime.now();
        var user = UserInfo.getUserId();
        if (row.CreatedDate == null)
        {
            row.CreatedDate = now;
            row.put("CreatedById", user);
            row.IsDeleted = false;
        }

        row.LastModifiedDate = now;
        row.put("LastModifiedById", user);
        row.put("SystemModstamp", now);
        LocalDatabase.StoreHandler(row);
    }

    private static ID MakeId(string prefix, int number) => ID.valueOf(prefix + number.ToString("000000000000", CultureInfo.InvariantCulture));
    private static ID NextId(string prefix) => MakeId(prefix, ++sequence);

    private static ID AsId(object value) => value as ID ?? (value is string { Length: 15 or 18 } text ? ID.valueOf(text) : null);
    private static string StripObject(string field) => field == null ? null : field.Substring(field.LastIndexOf('.') + 1);
    private static bool Is(string left, string right) => left != null && string.Equals(left, right, StringComparison.OrdinalIgnoreCase);

    private static IEnumerable<XElement> Children(XElement parent, string name) =>
        parent?.Elements().Where(e => e.Name.LocalName == name) ?? Enumerable.Empty<XElement>();
    private static XElement Child(XElement parent, string name) => Children(parent, name).FirstOrDefault();
    private static string Read(XElement parent, string name)
    {
        var value = Child(parent, name)?.Value.Trim();
        return string.IsNullOrEmpty(value) ? null : value;
    }
    private static bool Flag(XElement parent, string name) => Is(Read(parent, name), "true");

    private static Failure Fail(string code, string message) => new(new Database.Error { statusCode = code, message = message });

    private sealed class Failure : global::System.Exception
    {
        public Failure(Database.Error error) : base(error.message) => Error = error;
        public Database.Error Error { get; }
    }

    private sealed class Run
    {
        public Definition Definition;
        public Approval.ProcessRequest Request;
        public ProcessInstance Instance;
        public List<ID> Created = new();
    }

    private sealed class Definition
    {
        public ID Id;
        public string ObjectName, Name, Label, Description, HierarchyField;
        public bool Active, FinalApprovalLock, FinalRejectionLock, HierarchyOfOwner;
        public int Order;
        public Criteria Criteria;
        public global::System.Collections.Generic.List<(string Type, string Name)> Submitters;
        public global::System.Collections.Generic.List<Step> Steps = new();
        public global::System.Collections.Generic.List<string> InitialActions, FinalApprovalActions, FinalRejectionActions, RecallActions;
    }

    private sealed class Step
    {
        public ID Id;
        public string Name, Label, Description, IfCriteriaNotMet, RejectBehavior;
        public bool Unanimous;
        public Criteria Criteria;
        public global::System.Collections.Generic.List<(string Type, string Name)> Approvers;
        public global::System.Collections.Generic.List<string> ApprovalActions, RejectionActions;
    }

    private sealed class Criteria
    {
        public string ObjectName, Name, Formula, BooleanFilter;
        public global::System.Collections.Generic.List<(string Field, string Operation, string Value)> Items;
        public FormulaDefinition Compiled;
    }

    private sealed class FieldUpdate
    {
        public string Name, Field, Operation, Literal, Formula, LookupValue, LookupType, TargetObject;
        public FormulaDefinition Compiled;
    }
}
