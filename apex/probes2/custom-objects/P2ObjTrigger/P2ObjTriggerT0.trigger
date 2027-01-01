trigger P2ObjTriggerT0 on Widget__c (before insert) {
    for (Widget__c w : Trigger.new) w.Qty__c = 42;
}
