public class CoverageInlineSoqlBatch implements Database.Batchable<SObject> {
    private Set<Id> accountIds;

    public CoverageInlineSoqlBatch(Set<Id> accountIds) {
        this.accountIds = accountIds;
    }

    public Database.QueryLocator start(Database.BatchableContext context) {
        return Database.getQueryLocator([SELECT Id, Name FROM Account WHERE Id IN :accountIds]);
    }

    public void execute(Database.BatchableContext context, List<SObject> scope) {
        List<Account> updates = new List<Account>();
        for (SObject row : scope) {
            updates.add(new Account(Id = row.Id, Phone = 'Inline'));
        }
        update updates;
    }

    public void finish(Database.BatchableContext context) {
    }
}
