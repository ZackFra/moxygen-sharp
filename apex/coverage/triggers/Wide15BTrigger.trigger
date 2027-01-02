trigger Wide15BTrigger on Wide15B__c (before insert, after undelete) {
    Wide15BLog.run();
}
