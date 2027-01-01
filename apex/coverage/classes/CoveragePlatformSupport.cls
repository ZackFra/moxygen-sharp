public class CoveragePlatformSupport {
    public static List<String> received = new List<String>();
    public static List<String> errors = new List<String>();
    public static String batchError;
    public static Id publisher;
    public static Integer asyncQueries;
    public static Integer asyncCpu;
    public static Integer asyncUsed;

    public static void handle(List<CoverageSignal__e> events) {
        EventBus.TriggerContext ctx = EventBus.TriggerContext.currentContext();
        for (CoverageSignal__e e : events) {
            String msg = e.Message__c;
            if (msg == 'retry') {
                received.add('retry' + ctx.retries);
                if (ctx.lastError != null) errors.add(ctx.lastError);
                insert new Task(Subject = 'signal retry', Status = 'Completed');
                if (ctx.retries < 2) throw new EventBus.RetryableException('again');
            } else if (msg == 'checkpoint') {
                received.add(msg);
                ctx.setResumeCheckpoint(e.ReplayId);
                Assert.areEqual(e.ReplayId, ctx.getResumeCheckpoint());
                return;
            } else if (msg == 'chain') {
                received.add(msg);
                EventBus.publish(new CoverageCommit__e(Message__c = 'chained'));
            } else {
                Assert.isNotNull(e.ReplayId);
                Assert.isNotNull(e.EventUuid);
                Assert.areEqual(publisher, e.CreatedById);
                Assert.areEqual('AutomatedProcess', UserInfo.getUserType());
                received.add(msg);
            }
        }
    }

    public static void record() {
        asyncQueries = Limits.getLimitQueries();
        asyncCpu = Limits.getLimitCpuTime();
        asyncUsed = Limits.getQueries();
    }

    @future
    public static void later() {
        record();
    }

    public class Job implements Queueable {
        public void execute(QueueableContext c) {
            record();
        }
    }
}
