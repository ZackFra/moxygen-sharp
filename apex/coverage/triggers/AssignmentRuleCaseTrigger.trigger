trigger AssignmentRuleCaseTrigger on Case (before insert, after insert, before update, after update) {
    AssignmentRuleLog.record(Trigger.new, Trigger.oldMap);
}
