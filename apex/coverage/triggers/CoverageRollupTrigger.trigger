trigger CoverageRollupTrigger on CoverageRollup__c (before update, after update) {
    CoverageRollupTriggerLog.record();
}
