public class CoverageAsyncFlagScheduled implements Schedulable {
    private String label;
    private String followUp;

    public CoverageAsyncFlagScheduled(String label) {
        this.label = label;
        this.followUp = null;
        CoverageAsyncFlagStore.record(label + ':ctor');
    }

    public CoverageAsyncFlagScheduled(String label, String followUp) {
        this.label = label;
        this.followUp = followUp;
        CoverageAsyncFlagStore.record(label + ':ctor');
    }

    public void execute(SchedulableContext context) {
        CoverageAsyncFlagStore.record(label + ':execute');
        if (followUp == 'queueable') {
            System.enqueueJob(new CoverageAsyncFlagQueueable(label + ':fromScheduled'));
            CoverageAsyncFlagStore.record(label + ':afterEnqueue');
        } else if (followUp == 'batch') {
            Database.executeBatch(new CoverageAsyncFlagBatch(label + ':fromScheduled'));
            CoverageAsyncFlagStore.record(label + ':afterEnqueue');
        }
    }
}
