public class CoverageQueueable implements Queueable {
    public void execute(QueueableContext context) {
        insert new Account(Name = 'Queued');
    }
}
