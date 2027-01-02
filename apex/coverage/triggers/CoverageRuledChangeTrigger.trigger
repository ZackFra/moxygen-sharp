trigger CoverageRuledChangeTrigger on CoverageRuled__ChangeEvent (after insert) {
    for (CoverageRuled__ChangeEvent e : Trigger.new) {
        CoverageChangeLog.headers.add(e.ChangeEventHeader);
        CoverageChangeLog.values.add(e.Region__c);
    }
}
