public class ProbeB implements Database.Batchable<SObject> {
    public Database.QueryLocator start(Database.BatchableContext bc) { return Database.getQueryLocator('SELECT Id FROM Account'); }
    public void execute(Database.BatchableContext bc, List<Account> scope) {
        for (Account a : scope) { a.Phone = 'done'; }
        update scope;
    }
    public void finish(Database.BatchableContext bc) {}
}
