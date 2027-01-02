trigger Wide22DTrigger on Wide22D__c (before insert, before update, before delete, after insert, after update, after delete, after undelete) {
    Wide22DLog.run('P');
}
