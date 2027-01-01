using Apex.System;

namespace Apex.SObjects;

public partial class FlowDefinitionView
{
    public Apex.SObjects.EntityDefinition TriggerObjectOrEvent
    {
        get => GeneratedFieldAccess.Parent<Apex.SObjects.EntityDefinition>(this, "TriggerObjectOrEvent");
        set => AssignParent("TriggerObjectOrEvent", value);
    }
}

public partial class FlowDefinitionView
{
    // On this object LastModifiedBy is the name of the user.
    public new string LastModifiedBy { get => get("LastModifiedBy") as string; set => put("LastModifiedBy", value); }
}
