trigger CoverageEventTrigger on CoverageEvent__e (after insert) {
    for (CoverageEvent__e eventRecord : Trigger.new) {
        insert new Task(Subject = eventRecord.Message__c, Status = 'Completed');
    }
}
