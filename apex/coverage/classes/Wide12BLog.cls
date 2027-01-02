public class Wide12BLog {
    public static String mode;
    public static List<String> ops = new List<String>();

    public static void run() {
        String op = String.valueOf(Trigger.operationType);
        List<Opportunity> rows = Trigger.isDelete ? (List<Opportunity>) Trigger.old : (List<Opportunity>) Trigger.new;
        if (mode == null || rows[0].Name == null || !rows[0].Name.startsWith('w12')) return;
        ops.add(op + ':' + rows.size());
        Opportunity first = rows[0];
        if (mode == 'err:' + op) {
            for (Opportunity r : rows) if (r.Name == 'w12bad') { r.addError('one'); r.addError('two'); }
        } else if (mode == 'clone' && op == 'BEFORE_INSERT') {
            ops.add(first.isClone() ? 'clone' : 'plain');
        } else if (mode == 'updself' && op == 'BEFORE_UPDATE') {
            update new Opportunity(Id = first.Id, NextStep = 'x');
        } else if (mode == 'delself' && op == 'BEFORE_DELETE') {
            delete new Opportunity(Id = first.Id);
        } else if (mode == 'olderr' && op == 'BEFORE_UPDATE') {
            Trigger.old[0].addError('old');
        } else if (mode == 'add' && op == 'BEFORE_INSERT') {
            Trigger.new.add(new Opportunity());
        } else if (mode == 'updnew' && op == 'AFTER_INSERT') {
            update Trigger.new;
        }
    }
}
