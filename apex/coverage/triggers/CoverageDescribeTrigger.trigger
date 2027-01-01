trigger CoverageDescribeTrigger on CoverageDescribe__c (before insert, after insert) {
    for (CoverageDescribe__c record : Trigger.new) {
        if (Trigger.isBefore) {
            CoverageDescribeLog.beforeMaker = record.Maker__c;
            CoverageDescribeLog.beforeSeq = record.Seq__c;
            if (record.Name == 'fix') {
                record.Title__c = 'fixed';
            }
        } else {
            CoverageDescribeLog.afterSeq = record.Seq__c;
        }
    }
}
