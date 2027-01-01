trigger TrgItemTrigger on TrgItem__c (before insert, after insert, before update, after update, before delete, after delete, after undelete) {
    TrgItemLog.record();
}
