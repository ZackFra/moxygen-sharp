trigger FlowItemTrigger on FlowItem__c (before insert, before update, after insert, before delete) {
    if (Trigger.isDelete) {
        CovFlowTrace.deletes = [SELECT COUNT() FROM FlowLog__c WHERE Name = 'deleted'];
        return;
    }
    for (FlowItem__c rec : Trigger.new) {
        if (rec.Kind__c != 'order') {
            continue;
        }
        if (Trigger.isBefore) {
            rec.Trace__c = (rec.Trace__c == null ? '' : rec.Trace__c) + 'T';
        } else {
            CovFlowTrace.logsInAfterTrigger = [SELECT COUNT() FROM FlowLog__c WHERE Name = 'after'];
        }
    }
}
