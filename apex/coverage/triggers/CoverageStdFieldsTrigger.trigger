trigger CoverageStdFieldsTrigger on QuickText (before insert) {
    for (QuickText record : Trigger.new) {
        if (record.StdKey__c == 'trg') {
            record.StdMaker__c = 'Trigger';
        }
    }
    if (Trigger.new[0].StdKey__c == 'dyn') {
        Trigger.new[0].StdMaker__c = 'Dynamic';
    }
}
