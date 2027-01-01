public class B implements Database.Batchable<SObject> {
    public Database.QueryLocator start(Database.BatchableContext bc) { return Database.getQueryLocator([SELECT Id FROM Account]); }
    public void execute(Database.BatchableContext bc, List<Account> scope) { if (System.isBatch()) Trk.add(String.valueOf(scope.size())); }
    public void finish(Database.BatchableContext bc) { }
}
