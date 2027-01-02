// Wide14B
trigger Wide14BTrigger on Wide14B__c (before insert, after insert, before update, after update) {

    Wide14BLog.run();
}
