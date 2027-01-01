trigger CoverageRuleTrigger on CoverageRule__c (before insert, after insert, before update, after update) {
    if (Trigger.isBefore) {
        for (CoverageRule__c record : Trigger.new) {
            if (record.Note__c == 'break') {
                record.Amount__c = -1;
            } else if (record.Note__c == 'fix') {
                record.Amount__c = 50;
            }
        }
    }

    if (Trigger.isAfter) {
        CoverageRuleLog.afterCount += Trigger.new.size();
    }
}
