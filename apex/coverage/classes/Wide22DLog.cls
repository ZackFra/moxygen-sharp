public class Wide22DLog {
    public static String mode;
    public static String phase;
    public static List<String> ops = new List<String>();
    public static Id other;
    static String test;

    public static void arm(String m, String p) { mode = m; phase = p; ops.clear(); test = Request.getCurrent().getRequestId(); }
    public static String seen() { return String.join(ops, ' '); }

    public static void run(String owner) {
        if (mode == null) return;
        if (test != Request.getCurrent().getRequestId()) { arm(null, null); return; }
        String op = String.valueOf(Trigger.operationType);
        List<SObject> rows = Trigger.new != null ? Trigger.new : Trigger.old;
        SObject row = rows[0];
        ops.add(owner + '.' + op + Trigger.size);
        if (op != phase) return;
        if (mode == 'clear') rows.clear();
        if (mode == 'remove') rows.remove(0);
        if (mode == 'sort') rows.sort();
        if (mode == 'map') Trigger.newMap.remove(row.Id);
        if (mode == 'dml') update row;
        if (mode == 'start') Test.startTest();
        if (mode == 'stop') Test.stopTest();
        if (mode == 'error') row.addError('nope');
        if (mode == 'errors') {
            row.addError('Txt__c', 'one');
            row.addError('Num__c', 'two');
            row.addError('Txt__c', 'three');
            row.addError('four');
            for (Database.Error e : row.getErrors()) ops.add(e.getMessage());
        }
        if (mode == 'self') {
            Database.SaveResult r = Database.update(new Wide22D__c(Id = row.Id), false);
            ops.add(String.valueOf(r.getErrors()[0].getStatusCode()));
            Database.UpsertResult u = Database.upsert(new Wide22D__c(Id = row.Id), false);
            ops.add(String.valueOf(u.getErrors()[0].getStatusCode()));
        }
        if (mode == 'selfdelete') {
            Database.DeleteResult r = Database.delete(row.Id, false);
            ops.add(String.valueOf(r.getErrors()[0].getStatusCode()));
        }
        if (mode == 'selfundelete') undelete new Wide22D__c(Id = row.Id);
        if (mode == 'range') row.put('Num__c', 123456);
        if (mode == 'target') row.put('Lk__c', UserInfo.getUserId());
        if (mode == 'owner') row.put('OwnerId', null);
        if (mode == 'id') row.put('Id', other);
        if (mode == 'count') ops.add(String.valueOf(Integer.valueOf(row.get('Cnt__c'))));
        if (mode == 'master') ops.add(String.valueOf(row.get('MasterRecordId') != null));
        if (mode == 'limit') ops.add(String.valueOf(Limits.getDmlStatements()));
    }
}
