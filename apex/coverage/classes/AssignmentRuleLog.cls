public class AssignmentRuleLog {
    public static List<String> seen = new List<String>();
    public static void record(List<Case> rows, Map<Id, Case> olds) {
        for (Case c : rows) {
            if (c.Subject == null || !c.Subject.startsWith('route-log')) continue;
            String line = String.valueOf(Trigger.operationType) + ':' + String.valueOf(c.OwnerId).left(3);
            if (olds != null) line += '<' + String.valueOf(olds.get(c.Id).OwnerId).left(3);
            seen.add(line);
        }
    }
}
