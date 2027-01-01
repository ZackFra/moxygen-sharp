using Apex.System;

namespace Apex.SObjects;

public class ProcessDefinition : SObject
{
    public ProcessDefinition() : base("ProcessDefinition") { }
    public static Apex.System.SObjectType SObjectType => SchemaCatalog.GetType("ProcessDefinition");
    public static Apex.System.SObjectType getSObjectType() => SObjectType;
    public new string Name { get => get("Name") as string; set => put("Name", value); }
    public string DeveloperName { get => get("DeveloperName") as string; set => put("DeveloperName", value); }
    public new string Type { get => get("Type") as string; set => put("Type", value); }
    public new string Description { get => get("Description") as string; set => put("Description", value); }
    public string TableEnumOrId { get => get("TableEnumOrId") as string; set => put("TableEnumOrId", value); }
    public string LockType { get => get("LockType") as string; set => put("LockType", value); }
    public string State { get => get("State") as string; set => put("State", value); }
    public Apex.System.List<ProcessInstance> Instances => ApprovalRuntime.Children<ProcessInstance>(getSObjects("Instances"));
    public Apex.System.List<ProcessNode> Nodes => ApprovalRuntime.Children<ProcessNode>(getSObjects("Nodes"));
}

public class ProcessNode : SObject
{
    public ProcessNode() : base("ProcessNode") { }
    public static Apex.System.SObjectType SObjectType => SchemaCatalog.GetType("ProcessNode");
    public static Apex.System.SObjectType getSObjectType() => SObjectType;
    public new string Name { get => get("Name") as string; set => put("Name", value); }
    public string DeveloperName { get => get("DeveloperName") as string; set => put("DeveloperName", value); }
    public ID ProcessDefinitionId { get => get("ProcessDefinitionId") as ID; set => put("ProcessDefinitionId", value); }
    public ProcessDefinition ProcessDefinition => getSObject("ProcessDefinition") as ProcessDefinition;
    public new string Description { get => get("Description") as string; set => put("Description", value); }
}

public class ProcessInstance : SObject
{
    public ProcessInstance() : base("ProcessInstance") { }
    public static Apex.System.SObjectType SObjectType => SchemaCatalog.GetType("ProcessInstance");
    public static Apex.System.SObjectType getSObjectType() => SObjectType;
    public ID ProcessDefinitionId { get => get("ProcessDefinitionId") as ID; set => put("ProcessDefinitionId", value); }
    public ProcessDefinition ProcessDefinition => getSObject("ProcessDefinition") as ProcessDefinition;
    public ID TargetObjectId { get => get("TargetObjectId") as ID; set => put("TargetObjectId", value); }
    public SObject TargetObject => getSObject("TargetObject");
    public new string Status { get => get("Status") as string; set => put("Status", value); }
    public Datetime CompletedDate { get => get("CompletedDate") as Datetime; set => put("CompletedDate", value); }
    public ID LastActorId { get => get("LastActorId") as ID; set => put("LastActorId", value); }
    public User LastActor => getSObject("LastActor") as User;
    public ID SubmittedById { get => get("SubmittedById") as ID; set => put("SubmittedById", value); }
    public User SubmittedBy => getSObject("SubmittedBy") as User;
    public decimal? ElapsedTimeInDays { get => get("ElapsedTimeInDays") == null ? null : Convert.ToDecimal(get("ElapsedTimeInDays")); set => put("ElapsedTimeInDays", value); }
    public decimal? ElapsedTimeInHours { get => get("ElapsedTimeInHours") == null ? null : Convert.ToDecimal(get("ElapsedTimeInHours")); set => put("ElapsedTimeInHours", value); }
    public decimal? ElapsedTimeInMinutes { get => get("ElapsedTimeInMinutes") == null ? null : Convert.ToDecimal(get("ElapsedTimeInMinutes")); set => put("ElapsedTimeInMinutes", value); }
    public Apex.System.List<ProcessInstanceStep> Steps => ApprovalRuntime.Children<ProcessInstanceStep>(getSObjects("Steps"));
    public Apex.System.List<ProcessInstanceWorkitem> Workitems => ApprovalRuntime.Children<ProcessInstanceWorkitem>(getSObjects("Workitems"));
    public Apex.System.List<ProcessInstanceHistory> StepsAndWorkitems => ApprovalRuntime.Children<ProcessInstanceHistory>(getSObjects("StepsAndWorkitems"));
}

public class ProcessInstanceStep : SObject
{
    public ProcessInstanceStep() : base("ProcessInstanceStep") { }
    public static Apex.System.SObjectType SObjectType => SchemaCatalog.GetType("ProcessInstanceStep");
    public static Apex.System.SObjectType getSObjectType() => SObjectType;
    public ID ProcessInstanceId { get => get("ProcessInstanceId") as ID; set => put("ProcessInstanceId", value); }
    public ProcessInstance ProcessInstance => getSObject("ProcessInstance") as ProcessInstance;
    public string StepStatus { get => get("StepStatus") as string; set => put("StepStatus", value); }
    public ID StepNodeId { get => get("StepNodeId") as ID; set => put("StepNodeId", value); }
    public ProcessNode StepNode => getSObject("StepNode") as ProcessNode;
    public string Comments { get => get("Comments") as string; set => put("Comments", value); }
    public ID ActorId { get => get("ActorId") as ID; set => put("ActorId", value); }
    public SObject Actor => getSObject("Actor");
    public ID OriginalActorId { get => get("OriginalActorId") as ID; set => put("OriginalActorId", value); }
    public SObject OriginalActor => getSObject("OriginalActor");
    public decimal? ElapsedTimeInDays { get => get("ElapsedTimeInDays") == null ? null : Convert.ToDecimal(get("ElapsedTimeInDays")); set => put("ElapsedTimeInDays", value); }
    public decimal? ElapsedTimeInHours { get => get("ElapsedTimeInHours") == null ? null : Convert.ToDecimal(get("ElapsedTimeInHours")); set => put("ElapsedTimeInHours", value); }
    public decimal? ElapsedTimeInMinutes { get => get("ElapsedTimeInMinutes") == null ? null : Convert.ToDecimal(get("ElapsedTimeInMinutes")); set => put("ElapsedTimeInMinutes", value); }
}

public class ProcessInstanceWorkitem : SObject
{
    public ProcessInstanceWorkitem() : base("ProcessInstanceWorkitem") { }
    public static Apex.System.SObjectType SObjectType => SchemaCatalog.GetType("ProcessInstanceWorkitem");
    public static Apex.System.SObjectType getSObjectType() => SObjectType;
    public ID ProcessInstanceId { get => get("ProcessInstanceId") as ID; set => put("ProcessInstanceId", value); }
    public ProcessInstance ProcessInstance => getSObject("ProcessInstance") as ProcessInstance;
    public ID ActorId { get => get("ActorId") as ID; set => put("ActorId", value); }
    public SObject Actor => getSObject("Actor");
    public ID OriginalActorId { get => get("OriginalActorId") as ID; set => put("OriginalActorId", value); }
    public SObject OriginalActor => getSObject("OriginalActor");
    public decimal? ElapsedTimeInDays { get => get("ElapsedTimeInDays") == null ? null : Convert.ToDecimal(get("ElapsedTimeInDays")); set => put("ElapsedTimeInDays", value); }
    public decimal? ElapsedTimeInHours { get => get("ElapsedTimeInHours") == null ? null : Convert.ToDecimal(get("ElapsedTimeInHours")); set => put("ElapsedTimeInHours", value); }
    public decimal? ElapsedTimeInMinutes { get => get("ElapsedTimeInMinutes") == null ? null : Convert.ToDecimal(get("ElapsedTimeInMinutes")); set => put("ElapsedTimeInMinutes", value); }
}

public class ProcessInstanceHistory : SObject
{
    public ProcessInstanceHistory() : base("ProcessInstanceHistory") { }
    public static Apex.System.SObjectType SObjectType => SchemaCatalog.GetType("ProcessInstanceHistory");
    public static Apex.System.SObjectType getSObjectType() => SObjectType;
    public bool IsPending { get => get("IsPending") is true; set => put("IsPending", value); }
    public ID ProcessInstanceId { get => get("ProcessInstanceId") as ID; set => put("ProcessInstanceId", value); }
    public ProcessInstance ProcessInstance => getSObject("ProcessInstance") as ProcessInstance;
    public ID TargetObjectId { get => get("TargetObjectId") as ID; set => put("TargetObjectId", value); }
    public SObject TargetObject => getSObject("TargetObject");
    public string StepStatus { get => get("StepStatus") as string; set => put("StepStatus", value); }
    public ID ProcessNodeId { get => get("ProcessNodeId") as ID; set => put("ProcessNodeId", value); }
    public ProcessNode ProcessNode => getSObject("ProcessNode") as ProcessNode;
    public string Comments { get => get("Comments") as string; set => put("Comments", value); }
    public int? RemindersSent { get => get("RemindersSent") == null ? null : Convert.ToInt32(get("RemindersSent")); set => put("RemindersSent", value); }
    public ID ActorId { get => get("ActorId") as ID; set => put("ActorId", value); }
    public SObject Actor => getSObject("Actor");
    public ID OriginalActorId { get => get("OriginalActorId") as ID; set => put("OriginalActorId", value); }
    public SObject OriginalActor => getSObject("OriginalActor");
    public decimal? ElapsedTimeInDays { get => get("ElapsedTimeInDays") == null ? null : Convert.ToDecimal(get("ElapsedTimeInDays")); set => put("ElapsedTimeInDays", value); }
    public decimal? ElapsedTimeInHours { get => get("ElapsedTimeInHours") == null ? null : Convert.ToDecimal(get("ElapsedTimeInHours")); set => put("ElapsedTimeInHours", value); }
    public decimal? ElapsedTimeInMinutes { get => get("ElapsedTimeInMinutes") == null ? null : Convert.ToDecimal(get("ElapsedTimeInMinutes")); set => put("ElapsedTimeInMinutes", value); }
}
