public class CoverageRollupTriggerLog {
    public static Boolean enabled = false;
    public static Boolean reject = false;
    public static List<String> events = new List<String>();

    public static void record() {
        if (!enabled) {
            return;
        }
        for (CoverageRollup__c parent : (List<CoverageRollup__c>) Trigger.new) {
            CoverageRollup__c previous = (CoverageRollup__c) Trigger.oldMap.get(parent.Id);
            events.add((Trigger.isBefore ? 'before ' : 'after ') + previous.LineCount__c.intValue() + '>' + parent.LineCount__c.intValue() + ' ' + previous.AmountSum__c.intValue() + '>' + parent.AmountSum__c.intValue());
            if (Trigger.isBefore) {
                if (reject) {
                    parent.addError('Rejected by parent');
                }
                parent.Name = 'Rolled ' + parent.LineCount__c.intValue();
            }
        }
    }
}
