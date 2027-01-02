trigger CoverageCommitTrigger on CoverageCommit__e (after insert) {
    for (CoverageCommit__e e : Trigger.new) {
        CoveragePlatformSupport.received.add('commit:' + e.Message__c);
        if (e.Message__c == 'wide6d') CoverageWide6DTest.onEvent();
    }
}
