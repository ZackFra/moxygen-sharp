public class Wide13BLog {
    public static String mode;
    public static SObject held;
    public static List<String> ops = new List<String>();

    public static String seen() { return String.join(ops, ' '); }

    static void fail() { String s = null; s.length(); }

    public static void run() {
        if (mode == null) return;
        String op = String.valueOf(Trigger.operationType);
        List<SObject> rows = Trigger.isDelete ? Trigger.old : Trigger.new;
        String names = '';
        for (SObject r : rows) {
            String n = (String) r.get('Name');
            if (n != null && !n.startsWith('w13')) return;
            names += n == null ? '_' : n.substring(3);
        }
        if (names.replace('_', '') == '') return;
        ops.add(op + ':' + names);
        for (SObject r : rows) {
            String n = (String) r.get('Name');
            if (mode == 'err:' + op && n == 'w13bad') r.addError('nope');
            if (mode == 'two' && (op == 'BEFORE_INSERT' && n == 'w13b' || op == 'AFTER_INSERT' && n == 'w13a')) r.addError(n);
            if (mode == 'mut' && Trigger.isBefore && !Trigger.isDelete) r.put('Description', 'changed');
        }
        if (mode == 'held' && op == 'BEFORE_INSERT') held.addError('held');
        if (mode == 'fail' && op == 'BEFORE_INSERT') fail();
    }
}
