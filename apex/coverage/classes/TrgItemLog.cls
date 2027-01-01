public class TrgItemLog {
    public class Boom extends Exception {}
    public static List<String> ops = new List<String>();
    public static List<Integer> sizes = new List<Integer>();
    public static Map<String, String> shapes = new Map<String, String>();
    public static Map<String, String> seen = new Map<String, String>();
    public static Map<String, String> seenOld = new Map<String, String>();
    public static Integer depth = 0;
    public static Integer maxDepth = 0;
    public static String readOnlyError;

    public static void reset() {
        ops = new List<String>();
        sizes = new List<Integer>();
        shapes = new Map<String, String>();
        seen = new Map<String, String>();
        seenOld = new Map<String, String>();
        depth = 0;
        maxDepth = 0;
    }

    static String shape(Boolean present) { return present ? 'Y' : 'N'; }

    public static void record() {
        String op = String.valueOf(Trigger.operationType);
        ops.add(op);
        sizes.add(Trigger.size);
        shapes.put(op, shape(Trigger.new != null) + shape(Trigger.newMap != null) + shape(Trigger.old != null) + shape(Trigger.oldMap != null));
        Assert.isTrue(Trigger.isExecuting);
        Assert.areEqual(op.startsWith('BEFORE'), Trigger.isBefore);
        Assert.areEqual(op.startsWith('AFTER'), Trigger.isAfter);
        Assert.areEqual(op.endsWith('_INSERT'), Trigger.isInsert);
        Assert.areEqual(op.endsWith('_UPDATE'), Trigger.isUpdate);
        Assert.areEqual(op.endsWith('_DELETE'), Trigger.isDelete);
        Assert.areEqual(op.endsWith('_UNDELETE'), Trigger.isUndelete);

        List<TrgItem__c> rows = Trigger.isDelete ? (List<TrgItem__c>) Trigger.old : (List<TrgItem__c>) Trigger.new;
        Map<Id, TrgItem__c> newMap = Trigger.newMap;
        Map<Id, TrgItem__c> oldMap = Trigger.oldMap;
        for (TrgItem__c row : rows) {
            seen.put(op, row.Name + '|' + row.Note__c);
            if (newMap != null) {
                Assert.areEqual(row.Id, newMap.get(row.Id).Id);
                Assert.areEqual(row.Note__c, newMap.get(row.Id).Note__c);
            }
            if (oldMap != null) {
                TrgItem__c prior = oldMap.get(row.Id);
                seenOld.put(op, prior.Name + '|' + prior.Note__c);
            }
            handle(row, op, oldMap);
        }
    }

    static void handle(TrgItem__c row, String op, Map<Id, TrgItem__c> oldMap) {
        String mode = row.Mode__c;
        if (mode == null) return;
        if (mode == 'stamp' && Trigger.isBefore && !Trigger.isDelete) {
            row.Note__c = 'stamped';
        } else if (mode == 'err:' + op) {
            row.addError('record rejected');
            Assert.isTrue(row.hasErrors());
            Assert.areEqual('record rejected', row.getErrors()[0].getMessage());
        } else if (mode == 'ferr:' + op) {
            row.Note__c.addError('field rejected');
            Assert.areEqual('Note__c', row.getErrors()[0].getFields()[0]);
        } else if (mode == 'terr:' + op) {
            row.addError(TrgItem__c.Name, 'token rejected');
        } else if (mode == 'serr:' + op) {
            row.addError('Mode__c', 'named rejected');
        } else if (mode == 'boom:' + op) {
            insert new TrgParent__c(Name = 'side effect');
            throw new Boom('kaboom');
        } else if (mode == 'npe:' + op) {
            String nothing = null;
            nothing.length();
        } else if (mode == 'recurse' && op == 'AFTER_UPDATE') {
            depth++;
            if (depth > maxDepth) maxDepth = depth;
            try {
                update new TrgItem__c(Id = row.Id, Note__c = 'again');
            } finally {
                depth--;
            }
        } else if (mode == 'write') {
            TrgItem__c target = op == 'BEFORE_UPDATE' ? oldMap.get(row.Id) : row;
            if (op == 'BEFORE_INSERT') return;
            try {
                target.Note__c = 'illegal';
                readOnlyError = 'none';
            } catch (FinalException e) {
                readOnlyError = e.getMessage();
            }
            seen.put('ro:' + op, readOnlyError);
        }
    }
}
