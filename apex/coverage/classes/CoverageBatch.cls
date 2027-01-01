public class CoverageBatch implements Database.Batchable<SObject> {
    public Database.QueryLocator start(Database.BatchableContext context) {
        return Database.getQueryLocator('SELECT Id, Name FROM Account');
    }

    public void execute(Database.BatchableContext context, List<SObject> scope) {
        List<Account> updates = new List<Account>();
        for (SObject row : scope) {
            Account record = (Account) row;
            record.Phone = 'Batched';
            updates.add(record);
        }
        update updates;
    }

    public void finish(Database.BatchableContext context) {
        insert new Task(Subject = 'Batch finished', Status = 'Completed');
    }
}
