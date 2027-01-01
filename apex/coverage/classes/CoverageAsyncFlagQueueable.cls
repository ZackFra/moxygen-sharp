public class CoverageAsyncFlagQueueable implements Queueable {
    private String label;
    private Boolean chain;

    public CoverageAsyncFlagQueueable(String label) {
        this.label = label;
        this.chain = false;
        CoverageAsyncFlagStore.record(label + ':ctor');
    }

    public CoverageAsyncFlagQueueable(String label, Boolean chain) {
        this.label = label;
        this.chain = chain;
        CoverageAsyncFlagStore.record(label + ':ctor');
    }

    public void execute(QueueableContext context) {
        CoverageAsyncFlagStore.record(label + ':execute');
        if (chain == true) {
            System.enqueueJob(new CoverageAsyncFlagQueueable(label + ':child'));
            CoverageAsyncFlagStore.record(label + ':afterEnqueue');
        }
    }
}
