public class Wide14BLog {
    public class StopException extends Exception {}
    public static String mode;
    public static SObject held;
    public static List<String> ops = new List<String>();

    public static String seen() { return String.join(ops, ' '); }

    public static void stop() {
        Integer n = 1;

        n++;
        throw new StopException('stop');
    }

    public static void run() {
        if (mode == null) return;
        String op = String.valueOf(Trigger.operationType);
        List<Wide14B__c> rows = Trigger.new;
        String names = '';
        for (Wide14B__c r : rows) names += r.Name;
        ops.add(op + ':' + names);
        for (Wide14B__c r : rows) {
            if (mode == 'mix' && op == 'BEFORE_INSERT' && r.Name == 'b') r.addError('nope');
            if (mode == 'mix' && op == 'AFTER_INSERT' && r.Name == 'x') stop();
            if (mode == 'mut' && Trigger.isBefore) r.Txt__c = 'm';
            if (mode == 'grow' && op == 'BEFORE_INSERT' && r.Name == 'x') r.Txt__c = '0123456789abc';
        }
        if (mode == 'mut' && Trigger.isAfter) ops.add(held.get('Txt__c') + ':' + (held.get('Id') != null));
    }
}
