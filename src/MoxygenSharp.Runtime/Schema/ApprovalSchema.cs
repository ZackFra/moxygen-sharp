using Apex.SObjects;

namespace Apex.System;

public static partial class SchemaCatalog
{
    private const string ApprovalTargets = "Account,Contact,Opportunity,Lead,Case,Campaign,Order,Asset,Contract,Quote,WorkOrder,Entitlement,Solution,ServiceContract,Product2";

    private static void RegisterApprovalObjects()
    {
        RegisterApprovalObject("ProcessDefinition", "04a", () => new ProcessDefinition(), new ChildRelationshipDef[] { new ChildRelationshipDef("Instances", "ProcessInstance", "ProcessDefinitionId"), new ChildRelationshipDef("Nodes", "ProcessNode", "ProcessDefinitionId") },
            Field("ProcessDefinition", "Name", DisplayType.STRING),
            Field("ProcessDefinition", "DeveloperName", DisplayType.STRING),
            Field("ProcessDefinition", "Type", DisplayType.PICKLIST),
            Field("ProcessDefinition", "Description", DisplayType.STRING),
            Field("ProcessDefinition", "TableEnumOrId", DisplayType.STRING),
            Field("ProcessDefinition", "LockType", DisplayType.PICKLIST),
            Field("ProcessDefinition", "State", DisplayType.PICKLIST));
        RegisterApprovalObject("ProcessNode", "04b", () => new ProcessNode(), new ChildRelationshipDef[] {  },
            Field("ProcessNode", "Name", DisplayType.STRING),
            Field("ProcessNode", "DeveloperName", DisplayType.STRING),
            Field("ProcessNode", "ProcessDefinitionId", DisplayType.REFERENCE, "ProcessDefinition", "ProcessDefinition"),
            Field("ProcessNode", "Description", DisplayType.STRING));
        RegisterApprovalObject("ProcessInstance", "04g", () => new ProcessInstance(), new ChildRelationshipDef[] { new ChildRelationshipDef("Steps", "ProcessInstanceStep", "ProcessInstanceId"), new ChildRelationshipDef("Workitems", "ProcessInstanceWorkitem", "ProcessInstanceId"), new ChildRelationshipDef("StepsAndWorkitems", "ProcessInstanceHistory", "ProcessInstanceId") },
            Field("ProcessInstance", "ProcessDefinitionId", DisplayType.REFERENCE, "ProcessDefinition", "ProcessDefinition"),
            Field("ProcessInstance", "TargetObjectId", DisplayType.REFERENCE, "TargetObject", ApprovalTargets),
            Field("ProcessInstance", "Status", DisplayType.PICKLIST),
            Field("ProcessInstance", "CompletedDate", DisplayType.DATETIME),
            Field("ProcessInstance", "LastActorId", DisplayType.REFERENCE, "LastActor", "User"),
            Field("ProcessInstance", "SubmittedById", DisplayType.REFERENCE, "SubmittedBy", "User"),
            Field("ProcessInstance", "ElapsedTimeInDays", DisplayType.DOUBLE),
            Field("ProcessInstance", "ElapsedTimeInHours", DisplayType.DOUBLE),
            Field("ProcessInstance", "ElapsedTimeInMinutes", DisplayType.DOUBLE));
        RegisterApprovalObject("ProcessInstanceStep", "04h", () => new ProcessInstanceStep(), new ChildRelationshipDef[] {  },
            Field("ProcessInstanceStep", "ProcessInstanceId", DisplayType.REFERENCE, "ProcessInstance", "ProcessInstance"),
            Field("ProcessInstanceStep", "StepStatus", DisplayType.PICKLIST),
            Field("ProcessInstanceStep", "StepNodeId", DisplayType.REFERENCE, "StepNode", "ProcessNode"),
            Field("ProcessInstanceStep", "Comments", DisplayType.STRING),
            Field("ProcessInstanceStep", "ActorId", DisplayType.REFERENCE, "Actor", "User,Group"),
            Field("ProcessInstanceStep", "OriginalActorId", DisplayType.REFERENCE, "OriginalActor", "User,Group"),
            Field("ProcessInstanceStep", "ElapsedTimeInDays", DisplayType.DOUBLE),
            Field("ProcessInstanceStep", "ElapsedTimeInHours", DisplayType.DOUBLE),
            Field("ProcessInstanceStep", "ElapsedTimeInMinutes", DisplayType.DOUBLE));
        RegisterApprovalObject("ProcessInstanceWorkitem", "04i", () => new ProcessInstanceWorkitem(), new ChildRelationshipDef[] {  },
            Field("ProcessInstanceWorkitem", "ProcessInstanceId", DisplayType.REFERENCE, "ProcessInstance", "ProcessInstance"),
            Field("ProcessInstanceWorkitem", "ActorId", DisplayType.REFERENCE, "Actor", "User,Group"),
            Field("ProcessInstanceWorkitem", "OriginalActorId", DisplayType.REFERENCE, "OriginalActor", "User,Group"),
            Field("ProcessInstanceWorkitem", "ElapsedTimeInDays", DisplayType.DOUBLE),
            Field("ProcessInstanceWorkitem", "ElapsedTimeInHours", DisplayType.DOUBLE),
            Field("ProcessInstanceWorkitem", "ElapsedTimeInMinutes", DisplayType.DOUBLE));
        RegisterApprovalObject("ProcessInstanceHistory", "0PH", () => new ProcessInstanceHistory(), new ChildRelationshipDef[] {  },
            Field("ProcessInstanceHistory", "IsPending", DisplayType.BOOLEAN),
            Field("ProcessInstanceHistory", "ProcessInstanceId", DisplayType.REFERENCE, "ProcessInstance", "ProcessInstance"),
            Field("ProcessInstanceHistory", "TargetObjectId", DisplayType.REFERENCE, "TargetObject", ApprovalTargets),
            Field("ProcessInstanceHistory", "StepStatus", DisplayType.PICKLIST),
            Field("ProcessInstanceHistory", "ProcessNodeId", DisplayType.REFERENCE, "ProcessNode", "ProcessNode"),
            Field("ProcessInstanceHistory", "Comments", DisplayType.STRING),
            Field("ProcessInstanceHistory", "RemindersSent", DisplayType.INTEGER),
            Field("ProcessInstanceHistory", "ActorId", DisplayType.REFERENCE, "Actor", "User,Group"),
            Field("ProcessInstanceHistory", "OriginalActorId", DisplayType.REFERENCE, "OriginalActor", "User,Group"),
            Field("ProcessInstanceHistory", "ElapsedTimeInDays", DisplayType.DOUBLE),
            Field("ProcessInstanceHistory", "ElapsedTimeInHours", DisplayType.DOUBLE),
            Field("ProcessInstanceHistory", "ElapsedTimeInMinutes", DisplayType.DOUBLE));

        foreach (var target in ApprovalTargets.Split(','))
        {
            LinkApprovalChildren(target);
        }
    }

    private static void RegisterApprovalObject(string name, string prefix, Func<SObject> factory, ChildRelationshipDef[] children, params FieldDef[] fields)
    {
        Factories[name] = factory;
        RegisterStandard(name, prefix, SetupFields(name).Concat(new[] { Field(name, "IsDeleted", DisplayType.BOOLEAN) }).Concat(fields).ToArray(), children);
    }

    internal static void LinkApprovalChildren(string target)
    {
        if (target == null || !Types.TryGetValue(target, out var type))
        {
            return;
        }

        type.getDescribe().AddChildRelationship(new ChildRelationshipDef("ProcessInstances", "ProcessInstance", "TargetObjectId"));
        type.getDescribe().AddChildRelationship(new ChildRelationshipDef("ProcessSteps", "ProcessInstanceHistory", "TargetObjectId"));
    }

    internal static IEnumerable<string> ApprovalTargetNames() =>
        Types.Values.Where(type => type.getDescribe().getChildRelationships().Any(child => child.getRelationshipName() == "ProcessInstances"))
            .Select(type => type.ToString()).ToList();
}
