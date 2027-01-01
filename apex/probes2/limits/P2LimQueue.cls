@IsTest
private class P2LimQueue {
    @IsTest
    static void check() {
        System.enqueueJob(new Q());
        Assert.areEqual(1, Limits.getQueueableJobs(), '1 ;; Limits.getQueueableJobs()');
    }

    class Q implements Queueable { public void execute(QueueableContext c) { } }
}
