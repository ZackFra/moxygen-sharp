trigger RtItemTrigger on RtItem__c (before insert) {
    Trigger.new[0].put('Name', CoverageRtHelper.typeName());
}
