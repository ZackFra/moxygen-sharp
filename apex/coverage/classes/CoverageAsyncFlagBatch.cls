public class CoverageAsyncFlagBatch implements Database.Batchable<SObject> {
    private String label;
    private Boolean enqueueFollowUp;

    public CoverageAsyncFlagBatch(String label) {
        this.label = label;
        this.enqueueFollowUp = false;
    }

    public CoverageAsyncFlagBatch(String label, Boolean enqueueFollowUp) {
        this.label = label;
        this.enqueueFollowUp = enqueueFollowUp;
    }

    public Database.QueryLocator start(Database.BatchableContext context) {
        CoverageAsyncFlagStore.record(label + ':start');
        return Database.getQueryLocator('SELECT Id FROM Account');
    }

    public void execute(Database.BatchableContext context, List<SObject> scope) {
        CoverageAsyncFlagStore.record(label + ':execute');
        if (enqueueFollowUp == true) {
            System.enqueueJob(new CoverageAsyncFlagQueueable(label + ':fromBatch'));
            CoverageAsyncFlagStore.record(label + ':afterEnqueue');
        }
    }

    public void finish(Database.BatchableContext context) {
        CoverageAsyncFlagStore.record(label + ':finish');
    }
}
