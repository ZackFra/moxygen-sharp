namespace Apex.System;

public partial class SObject
{
    public List<Apex.SObjects.ProcessInstance> ProcessInstances => ApprovalRuntime.Children<Apex.SObjects.ProcessInstance>(getSObjects("ProcessInstances"));
    public List<Apex.SObjects.ProcessInstanceHistory> ProcessSteps => ApprovalRuntime.Children<Apex.SObjects.ProcessInstanceHistory>(getSObjects("ProcessSteps"));
}

public static partial class Approval
{
    public abstract class ProcessRequest
    {
        private string comments;
        private List<ID> nextApproverIds;

        public void setComments(string value) => comments = value;
        public string getComments() => comments;
        public void setNextApproverIds(IEnumerable<ID> value) => nextApproverIds = value == null ? null : new List<ID>(value);
        public List<ID> getNextApproverIds() => nextApproverIds;
    }

    public partial class ProcessSubmitRequest : ProcessRequest
    {
        private ID objectId;
        private ID submitterId;
        private string processDefinitionNameOrId;
        private bool? skipEntryCriteria;

        public void setObjectId(ID value) => objectId = value;
        public ID getObjectId() => objectId;
        public void setSubmitterId(ID value) => submitterId = value;
        public ID getSubmitterId() => submitterId;
        public void setProcessDefinitionNameOrId(string value) => processDefinitionNameOrId = value;
        public string getProcessDefinitionNameOrId() => processDefinitionNameOrId;
        public void setSkipEntryCriteria(bool value) => skipEntryCriteria = value;
        public bool? getSkipEntryCriteria() => skipEntryCriteria;
    }

    public partial class ProcessWorkitemRequest : ProcessRequest
    {
        private ID workitemId;
        private string action;

        public void setWorkitemId(ID value) => workitemId = value;
        public ID getWorkitemId() => workitemId;
        public void setAction(string value) => action = value;
        public string getAction() => action;
    }

    public partial class ProcessResult
    {
        public bool success { get; set; }
        public ID entityId { get; set; }
        public ID instanceId { get; set; }
        public string instanceStatus { get; set; }
        public List<ID> actorIds { get; set; } = new();
        public List<ID> newWorkitemIds { get; set; } = new();
        public List<Database.Error> errors { get; set; } = new();

        public bool isSuccess() => success;
        public ID getEntityId() => entityId;
        public ID getInstanceId() => instanceId;
        public string getInstanceStatus() => instanceStatus;
        public List<ID> getActorIds() => actorIds;
        public List<ID> getNewWorkitemIds() => newWorkitemIds;
        public List<Database.Error> getErrors() => errors;
    }

    public static ProcessResult process(ProcessRequest request) => process(request, true);
    public static ProcessResult process(ProcessRequest request, bool allOrNone)
    {
        if (request == null) throw new ListException("DML statement found null SObject at position 0");
        return process(new List<ProcessRequest> { request }, allOrNone)[0];
    }

    public static List<ProcessResult> process(IEnumerable<ProcessRequest> requests) => process(requests, true);
    public static List<ProcessResult> process(IEnumerable<ProcessRequest> requests, bool allOrNone)
    {
        Require(requests);
        return ApprovalRuntime.Process(requests.ToList(), allOrNone);
    }

    internal static void SetLocked(ID id, bool locked)
    {
        if (locked)
        {
            LockedIds.Add(id);
        }
        else
        {
            LockedIds.Remove(id);
        }
    }
}
